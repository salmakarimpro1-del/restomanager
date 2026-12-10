using System.Data;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;

namespace RestoManager.Services;

public interface IReservationService
{
    int DurationMinutes { get; }
    Task<ServiceResult> CreateAsync(int customerId, int tableId, DateTime startUtc, int partySize);
    Task<ServiceResult> UpdateAsync(int reservationId, int customerId, int tableId, DateTime startUtc, int partySize);
    Task<ServiceResult> CancelAsync(int reservationId);
    Task<List<DiningTable>> FindFreeTablesAsync(DateTime startUtc, int partySize);
}

public class ReservationService : IReservationService
{
    private readonly ApplicationDbContext _db;

    // RG-07 : durée standard de 2 heures, réglable avec "Reservations:DurationMinutes" dans appsettings.json.
    public int DurationMinutes { get; }

    public ReservationService(ApplicationDbContext db, IConfiguration config)
    {
        _db = db;
        var configured = config.GetValue<int?>("Reservations:DurationMinutes");
        DurationMinutes = configured is > 0 ? configured.Value : 120;
    }

    public Task<ServiceResult> CreateAsync(int customerId, int tableId, DateTime startUtc, int partySize)
        => SaveAsync(null, customerId, tableId, startUtc, partySize);

    public Task<ServiceResult> UpdateAsync(int reservationId, int customerId, int tableId, DateTime startUtc, int partySize)
        => SaveAsync(reservationId, customerId, tableId, startUtc, partySize);

    private async Task<ServiceResult> SaveAsync(int? reservationId, int customerId, int tableId, DateTime startUtc, int partySize)
    {
        if (partySize < 1)
            return ServiceResult.Fail("Le nombre de convives doit être au moins 1.");
        if (startUtc < DateTime.UtcNow)
            return ServiceResult.Fail("La date et l'heure doivent être dans le futur.");

        var endUtc = startUtc.AddMinutes(DurationMinutes);
        var excludeId = reservationId ?? 0;

        // BNF-03 : le test de chevauchement et l'enregistrement se font dans la même transaction.
        // Le niveau Serializable empêche deux personnes de réserver le même créneau en même temps.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId && c.IsActive);
            if (customer is null) return ServiceResult.Fail("Client introuvable.");

            var table = await _db.DiningTables.FirstOrDefaultAsync(t => t.Id == tableId && t.IsActive);
            if (table is null) return ServiceResult.Fail("Table introuvable.");
            if (table.Status == TableStatus.OutOfService)
                return ServiceResult.Fail("Cette table est hors service (RG-05).");
            if (partySize > table.Capacity)
                return ServiceResult.Fail($"La table {table.Number} n'a que {table.Capacity} places (RG-06).");

            var overlap = await _db.Reservations.AnyAsync(r =>
                r.TableId == tableId
                && r.Status == ReservationStatus.Confirmed
                && r.Id != excludeId
                && r.StartUtc < endUtc
                && r.EndUtc > startUtc);
            if (overlap)
                return ServiceResult.Fail("Cette table est déjà réservée sur ce créneau (RG-07).");

            Reservation reservation;
            if (reservationId is null)
            {
                reservation = new Reservation { Status = ReservationStatus.Confirmed };
                _db.Reservations.Add(reservation);
            }
            else
            {
                var existing = await _db.Reservations
                    .FirstOrDefaultAsync(r => r.Id == reservationId && r.Status == ReservationStatus.Confirmed);
                if (existing is null) return ServiceResult.Fail("Réservation introuvable ou déjà annulée.");
                reservation = existing;
            }

            reservation.CustomerId = customerId;
            reservation.TableId = tableId;
            reservation.StartUtc = startUtc;
            reservation.EndUtc = endUtc;
            reservation.PartySize = partySize;

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok(reservation.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException)
        {
            return ServiceResult.Fail("Une autre réservation est en cours d'enregistrement sur ce créneau. Veuillez réessayer.");
        }
    }

    // BF-37 / BF-38 : on annule, on ne supprime pas : l'historique est conservé.
    public async Task<ServiceResult> CancelAsync(int reservationId)
    {
        var reservation = await _db.Reservations.FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null) return ServiceResult.Fail("Réservation introuvable.");
        if (reservation.Status != ReservationStatus.Confirmed)
            return ServiceResult.Fail("Cette réservation ne peut plus être annulée.");

        reservation.Status = ReservationStatus.Cancelled;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(reservation.Id);
    }

    // BF-22 : tables libres pour une date, une heure et un nombre de convives.
    public async Task<List<DiningTable>> FindFreeTablesAsync(DateTime startUtc, int partySize)
    {
        var endUtc = startUtc.AddMinutes(DurationMinutes);

        var busyTableIds = _db.Reservations
            .Where(r => r.Status == ReservationStatus.Confirmed && r.StartUtc < endUtc && r.EndUtc > startUtc)
            .Select(r => r.TableId);

        return await _db.DiningTables
            .Where(t => t.IsActive
                        && t.Status != TableStatus.OutOfService
                        && t.Capacity >= partySize
                        && !busyTableIds.Contains(t.Id))
            .OrderBy(t => t.Capacity).ThenBy(t => t.Number)
            .ToListAsync();
    }
}