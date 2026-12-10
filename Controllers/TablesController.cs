using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

[Authorize(Roles = Roles.Front)]
public class TablesController : Controller
{
    private readonly ApplicationDbContext _db;
    public TablesController(ApplicationDbContext db) => _db = db;

    // BF-21 : état de chaque table. « Réservée » est calculé à partir des réservations en cours.
    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var tables = await _db.DiningTables.Where(t => t.IsActive).OrderBy(t => t.Number).ToListAsync();
        var reservedIds = await _db.Reservations
            .Where(r => r.Status == ReservationStatus.Confirmed && r.StartUtc <= now && r.EndUtc > now)
            .Select(r => r.TableId).Distinct().ToListAsync();

        var items = tables.Select(t => new TableListItem
        {
            Table = t,
            DisplayStatus = t.Status == TableStatus.Available && reservedIds.Contains(t.Id)
                ? TableStatus.Reserved
                : t.Status
        }).ToList();

        return View(items);
    }

    [Authorize(Roles = Roles.Managers)]
    public IActionResult Create() => View("Form", new TableForm { Capacity = 4 });

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create(TableForm form)
    {
        if (await _db.DiningTables.AnyAsync(t => t.Number == form.Number))
            ModelState.AddModelError(nameof(form.Number), "Ce numéro de table existe déjà.");
        if (!ModelState.IsValid) return View("Form", form);

        _db.DiningTables.Add(new DiningTable
        {
            Number = form.Number,
            Capacity = form.Capacity,
            Location = form.Location,
            Status = TableStatus.Available
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Table créée.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id)
    {
        var t = await _db.DiningTables.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (t is null) return NotFound();
        return View("Form", new TableForm { Id = t.Id, Number = t.Number, Capacity = t.Capacity, Location = t.Location });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id, TableForm form)
    {
        var t = await _db.DiningTables.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (t is null) return NotFound();

        if (await _db.DiningTables.AnyAsync(x => x.Number == form.Number && x.Id != id))
            ModelState.AddModelError(nameof(form.Number), "Ce numéro de table existe déjà.");
        if (!ModelState.IsValid)
        {
            form.Id = id;
            return View("Form", form);
        }

        t.Number = form.Number;
        t.Capacity = form.Capacity;
        t.Location = form.Location;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Table modifiée.";
        return RedirectToAction(nameof(Index));
    }

    // BF-23 / RG-05 : mise hors service, ou remise en service. Impossible si une commande est en cours.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> ToggleOutOfService(int id)
    {
        var t = await _db.DiningTables.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (t is null) return NotFound();

        if (t.Status == TableStatus.OutOfService)
        {
            t.Status = TableStatus.Available;
            TempData["Success"] = $"La table {t.Number} est de nouveau en service.";
        }
        else
        {
            if (await HasActiveOrderAsync(id))
            {
                TempData["Error"] = "Cette table a une commande en cours : impossible de la mettre hors service.";
                return RedirectToAction(nameof(Index));
            }
            t.Status = TableStatus.OutOfService;
            TempData["Success"] = $"La table {t.Number} est hors service.";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // RG-11 : une table qui a un passé est désactivée, jamais effacée.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _db.DiningTables.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (t is null) return NotFound();

        if (await HasActiveOrderAsync(id))
        {
            TempData["Error"] = "Cette table a une commande en cours : impossible de la supprimer.";
            return RedirectToAction(nameof(Index));
        }

        var hasHistory = await _db.Orders.AnyAsync(o => o.TableId == id)
                         || await _db.Reservations.AnyAsync(r => r.TableId == id);
        if (hasHistory)
        {
            t.IsActive = false;
            t.Status = TableStatus.OutOfService;
            TempData["Success"] = $"La table {t.Number} a un historique : elle est désactivée et conservée dans les archives.";
        }
        else
        {
            _db.DiningTables.Remove(t);
            TempData["Success"] = "Table supprimée.";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private Task<bool> HasActiveOrderAsync(int tableId) =>
        _db.Orders.AnyAsync(o => o.TableId == tableId && o.Status < OrderStatus.Completed);
}