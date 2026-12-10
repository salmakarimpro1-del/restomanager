using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

[Authorize]
public class CategoriesController : Controller
{
    private readonly ApplicationDbContext _db;
    public CategoriesController(ApplicationDbContext db) => _db = db;

    // Tous les profils connectés peuvent consulter.
    public async Task<IActionResult> Index()
    {
        var list = await _db.Categories
            .Include(c => c.MenuItems)
            .OrderBy(c => c.Name)
            .ToListAsync();
        return View(list);
    }

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View(new CategoryForm());

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CategoryForm form)
    {
        form.Name = form.Name?.Trim() ?? string.Empty;
        if (await _db.Categories.AnyAsync(c => c.Name == form.Name))
            ModelState.AddModelError(nameof(form.Name), "Cette catégorie existe déjà.");
        if (!ModelState.IsValid) return View(form);

        _db.Categories.Add(new Category { Name = form.Name, Description = form.Description });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Catégorie créée.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c is null) return NotFound();
        return View(new CategoryForm { Id = c.Id, Name = c.Name, Description = c.Description });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id, CategoryForm form)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c is null) return NotFound();

        form.Name = form.Name?.Trim() ?? string.Empty;
        if (await _db.Categories.AnyAsync(x => x.Name == form.Name && x.Id != id))
            ModelState.AddModelError(nameof(form.Name), "Cette catégorie existe déjà.");
        if (!ModelState.IsValid) return View(form);

        c.Name = form.Name;
        c.Description = form.Description;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Catégorie modifiée.";
        return RedirectToAction(nameof(Index));
    }

    // BF-13 / RG-10 : suppression refusée si la catégorie contient des plats.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Categories.Include(x => x.MenuItems).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();

        if (c.MenuItems.Any())
        {
            TempData["Error"] = "Impossible de supprimer une catégorie qui contient des plats.";
            return RedirectToAction(nameof(Index));
        }

        _db.Categories.Remove(c);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Catégorie supprimée.";
        return RedirectToAction(nameof(Index));
    }
}
