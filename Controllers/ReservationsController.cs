using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.Services;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

[Authorize(Roles = Roles.Front)]
public class ReservationsController : Controller
{
    private const int PageSize = 10;
    private readonly ApplicationDbContext _db;
    private readonly IReservationService _service;

    public ReservationsController(ApplicationDbContext db, IReservationService service)
    {
        _db = db;
        _service = service;
    }

    // L'utilisateur saisit l'heure locale ; la base stocke l'heure UTC.
    private static DateTime ToUtc(DateTime local) =>
        DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();

    private static DateTime NextHour()
    {
        var n = DateTime.Now.AddHours(1);
        return new DateTime(n.Year, n.Month, n.Day, n.Hour, 0, 0);
    }

    // Par défaut : aujourd'hui et à venir. « Historique » affiche tout (BF-38).
    public async Task<IActionResult> Index(DateTime? date, bool history = false, int page = 1)
    {
        var query = _db.Reservations.Include(r => r.Customer).Include(r => r.Table).AsQueryable();

        if (date.HasValue)
        {
            var dayStart = ToUtc(date.Value.Date);
            var dayEnd = dayStart.AddDays(1);
            query = query.Where(r => r.StartUtc >= dayStart && r.StartUtc < dayEnd);
        }
        else if (!history)
        {
            var todayStart = ToUtc(DateTime.Today);
            query = query.Where(r => r.StartUtc >= todayStart);
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        query = history && !date.HasValue
            ? query.OrderByDescending(r => r.StartUtc)
            : query.OrderBy(r => r.StartUtc);

        var items = await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        return View(new ReservationListViewModel
        {
            Items = items, Date = date, History = history, Page = page, TotalPages = totalPages
        });
    }

    // BF-22 : trouver les tables libres.
    public async Task<IActionResult> FreeTables(DateTime? start, int partySize = 2)
    {
        var vm = new FreeTablesViewModel
        {
            Start = start ?? NextHour(),
            PartySize = partySize,
            DurationMinutes = _service.DurationMinutes
        };

        if (start.HasValue && partySize >= 1)
        {
            vm.Searched = true;
            vm.Tables = await _service.FindFreeTablesAsync(ToUtc(start.Value), partySize);
        }
        return View(vm);
    }

    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create(int? tableId, DateTime? start, int? partySize, int? customerId)
    {
        var form = new ReservationForm
        {
            TableId = tableId ?? 0,
            CustomerId = customerId ?? 0,
            Start = start ?? NextHour(),
            PartySize = partySize ?? 2
        };
        await FillListsAsync(form);
        return View("Form", form);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create(ReservationForm form)
    {
        if (!ModelState.IsValid)
        {
            await FillListsAsync(form);
            return View("Form", form);
        }

        var result = await _service.CreateAsync(form.CustomerId, form.TableId, ToUtc(form.Start!.Value), form.PartySize);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await FillListsAsync(form);
            return View("Form", form);
        }

        TempData["Success"] = "Réservation enregistrée.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id)
    {
        var r = await _db.Reservations.FirstOrDefaultAsync(x => x.Id == id && x.Status == ReservationStatus.Confirmed);
        if (r is null) return NotFound();

        var form = new ReservationForm
        {
            Id = r.Id,
            CustomerId = r.CustomerId,
            TableId = r.TableId,
            Start = r.StartUtc.ToLocalTime(),
            PartySize = r.PartySize
        };
        await FillListsAsync(form);
        return View("Form", form);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id, ReservationForm form)
    {
        if (!ModelState.IsValid)
        {
            form.Id = id;
            await FillListsAsync(form);
            return View("Form", form);
        }

        var result = await _service.UpdateAsync(id, form.CustomerId, form.TableId, ToUtc(form.Start!.Value), form.PartySize);
        if (!result.Success)
        {
            form.Id = id;
            ModelState.AddModelError(string.Empty, result.Error!);
            await FillListsAsync(form);
            return View("Form", form);
        }

        TempData["Success"] = "Réservation modifiée.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await _service.CancelAsync(id);
        if (result.Success) TempData["Success"] = "Réservation annulée.";
        else TempData["Error"] = result.Error;
        return RedirectToAction(nameof(Index));
    }

    private async Task FillListsAsync(ReservationForm form)
    {
        var customers = await _db.Customers.Where(c => c.IsActive).OrderBy(c => c.FullName).ToListAsync();
        form.Customers = customers.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = $"{c.FullName} ({c.Phone})",
            Selected = c.Id == form.CustomerId
        }).ToList();

        var tables = await _db.DiningTables
            .Where(t => t.IsActive && t.Status != TableStatus.OutOfService)
            .OrderBy(t => t.Number).ToListAsync();
        form.Tables = tables.Select(t => new SelectListItem
        {
            Value = t.Id.ToString(),
            Text = $"Table {t.Number} ({t.Capacity} places{(string.IsNullOrWhiteSpace(t.Location) ? "" : ", " + t.Location)})",
            Selected = t.Id == form.TableId
        }).ToList();
    }
}