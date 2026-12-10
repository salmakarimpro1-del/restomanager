using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

// Serveur : consultation. Administrateur et gestionnaire : gestion complète.
[Authorize(Roles = Roles.Front)]
public class CustomersController : Controller
{
    private const int PageSize = 10;
    private readonly ApplicationDbContext _db;
    public CustomersController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        var query = _db.Customers.Where(c => c.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.FullName.Contains(term)
                                     || c.Phone.Contains(term)
                                     || (c.Email != null && c.Email.Contains(term)));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query.OrderBy(c => c.FullName)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        return View(new CustomerListViewModel { Items = items, Q = q, Page = page, TotalPages = totalPages });
    }

    // BF-40 : fiche du client avec l'historique de ses réservations.
    public async Task<IActionResult> Details(int id)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
        if (customer is null) return NotFound();

        var reservations = await _db.Reservations.Include(r => r.Table)
            .Where(r => r.CustomerId == id)
            .OrderByDescending(r => r.StartUtc)
            .ToListAsync();

        return View(new CustomerDetailsViewModel { Customer = customer, Reservations = reservations });
    }

    [Authorize(Roles = Roles.Managers)]
    public IActionResult Create() => View("Form", new CustomerForm());

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Create(CustomerForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);

        _db.Customers.Add(new Customer
        {
            FullName = form.FullName.Trim(),
            Phone = form.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(form.Email) ? null : form.Email.Trim()
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Client créé.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (c is null) return NotFound();
        return View("Form", new CustomerForm { Id = c.Id, FullName = c.FullName, Phone = c.Phone, Email = c.Email });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Edit(int id, CustomerForm form)
    {
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (c is null) return NotFound();
        if (!ModelState.IsValid)
        {
            form.Id = id;
            return View("Form", form);
        }

        c.FullName = form.FullName.Trim();
        c.Phone = form.Phone.Trim();
        c.Email = string.IsNullOrWhiteSpace(form.Email) ? null : form.Email.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = "Client modifié.";
        return RedirectToAction(nameof(Index));
    }

    // RG-11 : un client qui a un passé est désactivé, jamais effacé.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Managers)]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Customers.FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (c is null) return NotFound();

        if (await _db.Reservations.AnyAsync(r => r.CustomerId == id))
        {
            c.IsActive = false;
            TempData["Success"] = $"« {c.FullName} » a un historique de réservations : il est désactivé et conservé dans les archives.";
        }
        else
        {
            _db.Customers.Remove(c);
            TempData["Success"] = "Client supprimé.";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}