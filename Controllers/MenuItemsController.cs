using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

[Authorize]
public class MenuItemsController : Controller
{
    private const int PageSize = 10;
    private const long MaxImageBytes = 2 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;

    public MenuItemsController(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // BF-16 : recherche et filtres, avec pagination (BNF-04).
    public async Task<IActionResult> Index(string? q, int? categoryId, string? availability, int page = 1)
    {
        var query = _db.MenuItems.Include(m => m.Category).Where(m => m.IsActive);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m => m.Name.Contains(term));
        }
        if (categoryId.HasValue)
            query = query.Where(m => m.CategoryId == categoryId.Value);
        if (availability == "yes")
            query = query.Where(m => m.IsAvailable);
        else if (availability == "no")
            query = query.Where(m => !m.IsAvailable);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query
            .OrderBy(m => m.Category.Name).ThenBy(m => m.Name)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync();

        return View(new MenuItemListViewModel
        {
            Items = items,
            Q = q,
            CategoryId = categoryId,
            Availability = availability,
            Page = page,
            TotalPages = totalPages,
            Categories = await CategoryListAsync(categoryId)
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var item = await _db.MenuItems.Include(m => m.Category)
            .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        return item is null ? NotFound() : View(item);
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        var form = new MenuItemForm { IsAvailable = true, PrepMinutes = 10 };
        form.Categories = await CategoryListAsync();
        return View("Form", form);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(MenuItemForm form)
    {
        await ValidateAsync(form);
        if (!ModelState.IsValid)
        {
            form.Categories = await CategoryListAsync(form.CategoryId);
            return View("Form", form);
        }

        var item = new MenuItem
        {
            Name = form.Name.Trim(),
            Description = form.Description,
            Price = form.Price,
            CategoryId = form.CategoryId,
            IsAvailable = form.IsAvailable,
            PrepMinutes = form.PrepMinutes,
            ImagePath = await SaveImageAsync(form.ImageFile)
        };
        _db.MenuItems.Add(item);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Plat créé.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        if (item is null) return NotFound();

        var form = new MenuItemForm
        {
            Id = item.Id,
            Name = item.Name,
            Description = item.Description,
            Price = item.Price,
            CategoryId = item.CategoryId,
            IsAvailable = item.IsAvailable,
            PrepMinutes = item.PrepMinutes,
            ExistingImagePath = item.ImagePath,
            Categories = await CategoryListAsync(item.CategoryId)
        };
        return View("Form", form);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id, MenuItemForm form)
    {
        var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        if (item is null) return NotFound();

        await ValidateAsync(form);
        if (!ModelState.IsValid)
        {
            form.Id = id;
            form.ExistingImagePath = item.ImagePath;
            form.Categories = await CategoryListAsync(form.CategoryId);
            return View("Form", form);
        }

        var newImage = await SaveImageAsync(form.ImageFile);
        if (newImage is not null)
        {
            DeleteImage(item.ImagePath);
            item.ImagePath = newImage;
        }

        item.Name = form.Name.Trim();
        item.Description = form.Description;
        item.Price = form.Price;
        item.CategoryId = form.CategoryId;
        item.IsAvailable = form.IsAvailable;
        item.PrepMinutes = form.PrepMinutes;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Plat modifié.";
        return RedirectToAction(nameof(Index));
    }

    // BF-17 : disponible / indisponible en un geste.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ToggleAvailability(int id)
    {
        var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        if (item is null) return NotFound();

        item.IsAvailable = !item.IsAvailable;
        await _db.SaveChangesAsync();

        TempData["Success"] = item.IsAvailable
            ? $"« {item.Name} » est de nouveau disponible."
            : $"« {item.Name} » est maintenant indisponible.";
        return RedirectToAction(nameof(Index));
    }

    // BF-19 / RG-11 : un plat déjà commandé est désactivé, jamais effacé.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        if (item is null) return NotFound();

        var alreadyOrdered = await _db.OrderItems.AnyAsync(o => o.MenuItemId == id);
        if (alreadyOrdered)
        {
            item.IsActive = false;
            item.IsAvailable = false;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"« {item.Name} » a déjà été commandé : il est désactivé (il reste dans l'historique).";
            return RedirectToAction(nameof(Index));
        }

        var recipe = await _db.Recipes.FirstOrDefaultAsync(r => r.MenuItemId == id);
        if (recipe is not null) _db.Recipes.Remove(recipe);

        _db.MenuItems.Remove(item);
        await _db.SaveChangesAsync();
        DeleteImage(item.ImagePath);

        TempData["Success"] = "Plat supprimé.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<List<SelectListItem>> CategoryListAsync(int? selected = null)
    {
        var cats = await _db.Categories.OrderBy(c => c.Name).ToListAsync();
        return cats.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.Name,
            Selected = selected == c.Id
        }).ToList();
    }

    private async Task ValidateAsync(MenuItemForm form)
    {
        if (!await _db.Categories.AnyAsync(c => c.Id == form.CategoryId))
            ModelState.AddModelError(nameof(form.CategoryId), "Catégorie introuvable.");

        var file = form.ImageFile;
        if (file is { Length: > 0 })
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext) || !file.ContentType.StartsWith("image/"))
                ModelState.AddModelError(nameof(form.ImageFile), "Formats acceptés : JPG, PNG, WEBP.");
            else if (file.Length > MaxImageBytes)
                ModelState.AddModelError(nameof(form.ImageFile), "L'image ne doit pas dépasser 2 Mo.");
        }
    }

    private async Task<string?> SaveImageAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0) return null;

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var folder = Path.Combine(_env.WebRootPath, "images", "menu");
        Directory.CreateDirectory(folder);

        var name = $"{Guid.NewGuid():N}{ext}";
        await using var stream = System.IO.File.Create(Path.Combine(folder, name));
        await file.CopyToAsync(stream);
        return $"/images/menu/{name}";
    }

    private void DeleteImage(string? path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("/images/menu/")) return;
        var full = Path.Combine(_env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
    }
}