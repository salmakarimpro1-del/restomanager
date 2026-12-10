using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.Services;
using RestoManager.ViewModels;

namespace Restomanager.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private const int PageSize = 10;
    private readonly ApplicationDbContext _db;
    private readonly IOrderService _orders;

    public OrdersController(ApplicationDbContext db, IOrderService orders)
    {
        _db = db;
        _orders = orders;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private IList<string> UserRoles => Roles.All.Where(r => User.IsInRole(r)).ToList();

    // BF-33 : un serveur (sans autre profil) ne voit que ses propres commandes.
    private bool ServerOnly =>
        User.IsInRole(Roles.Serveur)
        && !User.IsInRole(Roles.Admin)
        && !User.IsInRole(Roles.Gestionnaire)
        && !User.IsInRole(Roles.Cuisinier);

    private bool IsFront =>
        User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Gestionnaire) || User.IsInRole(Roles.Serveur);

    private void Flash(ServiceResult result, string success)
    {
        if (result.Success) TempData["Success"] = success;
        else TempData["Error"] = result.Error;
    }

    [Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> Index(string? status, int page = 1)
    {
        var uid = UserId;
        var query = _db.Orders
            .Include(o => o.Table).Include(o => o.Server)
            .Include(o => o.Items).Include(o => o.Payments)
            .AsQueryable();

        if (ServerOnly) query = query.Where(o => o.ServerId == uid);

        if (string.IsNullOrEmpty(status) || status == "active")
            query = query.Where(o => o.Status < OrderStatus.Completed);
        else if (status != "all" && Enum.TryParse<OrderStatus>(status, out var parsed))
            query = query.Where(o => o.Status == parsed);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query.OrderByDescending(o => o.CreatedUtc)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        return View(new OrderListViewModel { Items = items, Status = status, Page = page, TotalPages = totalPages });
    }

    // BF-24 : ouvrir une commande pour une table libre.
    [Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> Create()
    {
        var busyIds = _db.Orders.Where(o => o.Status < OrderStatus.Completed).Select(o => o.TableId);
        var tables = await _db.DiningTables
            .Where(t => t.IsActive && t.Status != TableStatus.OutOfService && !busyIds.Contains(t.Id))
            .OrderBy(t => t.Number).ToListAsync();

        return View(new OrderCreateViewModel
        {
            Tables = tables.Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = $"Table {t.Number} ({t.Capacity} places{(string.IsNullOrWhiteSpace(t.Location) ? "" : ", " + t.Location)})"
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> Create(int tableId)
    {
        var result = await _orders.CreateOrderAsync(tableId, UserId);
        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Create));
        }
        TempData["Success"] = "Commande ouverte. Ajoutez des plats.";
        return RedirectToAction(nameof(Details), new { id = result.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Table).Include(o => o.Server)
            .Include(o => o.Items).ThenInclude(i => i.MenuItem)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();
        if (ServerOnly && order.ServerId != UserId) return Forbid();

        var canEdit = order.Status == OrderStatus.Pending && IsFront;
        var canPay = IsFront
                     && order.Status is OrderStatus.Confirmed or OrderStatus.InPreparation or OrderStatus.Ready or OrderStatus.Served
                     && order.RemainingAmount > 0;

        var vm = new OrderDetailsViewModel
        {
            Order = order,
            NextStatuses = OrderWorkflow.NextStatuses(order.Status, UserRoles),
            CanEditItems = canEdit,
            CanPay = canPay
        };

        if (canEdit)
        {
            // BF-18 : seuls les plats disponibles sont proposés.
            var plats = await _db.MenuItems.Include(m => m.Category)
                .Where(m => m.IsActive && m.IsAvailable)
                .OrderBy(m => m.Category.Name).ThenBy(m => m.Name).ToListAsync();
            var groups = plats.Select(m => m.Category.Name).Distinct()
                .ToDictionary(n => n, n => new SelectListGroup { Name = n });
            vm.Menu = plats.Select(m => new SelectListItem
            {
                Value = m.Id.ToString(),
                Text = $"{m.Name} - {m.Price:0.00} MAD",
                Group = groups[m.Category.Name]
            }).ToList();
        }

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> AddItem(int orderId, int menuItemId, int quantity)
    {
        var result = await _orders.AddItemAsync(orderId, menuItemId, quantity, UserId, UserRoles);
        Flash(result, "Plat ajouté.");
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> RemoveItem(int orderId, int itemId)
    {
        var result = await _orders.RemoveItemAsync(itemId, UserId, UserRoles);
        Flash(result, "Article retiré.");
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int id, OrderStatus newStatus, string? cancelReason, string? returnTo)
    {
        var result = await _orders.ChangeStatusAsync(id, newStatus, UserId, UserRoles, cancelReason);
        Flash(result, $"Commande passée à l'état « {OrderStatusInfo.Label(newStatus)} ».");

        if (returnTo == "kitchen") return RedirectToAction(nameof(Kitchen));
        return RedirectToAction(nameof(Details), new { id });
    }

    // Hypothèse du cahier des charges : le serveur peut encaisser ses propres commandes.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Front)]
    public async Task<IActionResult> AddPayment(int id, decimal amount, PaymentMethod method)
    {
        var serverId = await _db.Orders.Where(o => o.Id == id).Select(o => o.ServerId).FirstOrDefaultAsync();
        if (serverId is null) return NotFound();
        if (ServerOnly && serverId != UserId) return Forbid();

        var result = await _orders.AddPaymentAsync(id, amount, method, UserId);
        Flash(result, "Paiement enregistré.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // BF-32 : écran cuisine.
    [Authorize(Roles = Roles.Cuisinier + "," + Roles.Managers)]
    public async Task<IActionResult> Kitchen()
    {
        var orders = await _db.Orders
            .Include(o => o.Table)
            .Include(o => o.Items).ThenInclude(i => i.MenuItem)
            .Where(o => o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.InPreparation)
            .OrderBy(o => o.CreatedUtc)
            .ToListAsync();
        return View(orders);
    }
}