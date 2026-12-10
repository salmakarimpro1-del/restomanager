using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;

namespace RestoManager.Services;

public interface IOrderService
{
    Task<ServiceResult> CreateOrderAsync(int tableId, string serverId);
    Task<ServiceResult> AddItemAsync(int orderId, int menuItemId, int quantity, string userId, IList<string> roles);
    Task<ServiceResult> RemoveItemAsync(int orderItemId, string userId, IList<string> roles);
    Task<ServiceResult> ChangeStatusAsync(int orderId, OrderStatus newStatus, string userId, IList<string> roles, string? cancelReason = null);
    Task<ServiceResult> AddPaymentAsync(int orderId, decimal amount, PaymentMethod method, string userId);
}

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _db;
    public OrderService(ApplicationDbContext db) => _db = db;

    // BF-33 : un serveur (sans autre profil) ne touche qu'à ses propres commandes.
    private static bool IsServerOnly(IEnumerable<string> roles) =>
        roles.Contains(Roles.Serveur) &&
        !roles.Any(r => r is Roles.Admin or Roles.Gestionnaire or Roles.Cuisinier);

    public async Task<ServiceResult> CreateOrderAsync(int tableId, string serverId)
    {
        var table = await _db.DiningTables.FirstOrDefaultAsync(t => t.Id == tableId && t.IsActive);
        if (table is null) return ServiceResult.Fail("Table introuvable.");
        if (table.Status == TableStatus.OutOfService)
            return ServiceResult.Fail("Cette table est hors service (RG-05).");

        var busy = await _db.Orders.AnyAsync(o => o.TableId == tableId && o.Status < OrderStatus.Completed);
        if (busy) return ServiceResult.Fail("Cette table a déjà une commande en cours (RG-04).");

        var order = new CustomerOrder { TableId = tableId, ServerId = serverId, Status = OrderStatus.Pending };
        _db.Orders.Add(order);
        table.Status = TableStatus.Occupied;

        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // L'index unique filtré a bloqué une création simultanée sur la même table.
            return ServiceResult.Fail("La table vient d'être prise par une autre commande.");
        }
        return ServiceResult.Ok(order.Id);
    }

    public async Task<ServiceResult> AddItemAsync(int orderId, int menuItemId, int quantity, string userId, IList<string> roles)
    {
        if (quantity <= 0) return ServiceResult.Fail("La quantité doit être supérieure à zéro (RG-01).");

        var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null) return ServiceResult.Fail("Commande introuvable.");
        if (IsServerOnly(roles) && order.ServerId != userId) return ServiceResult.Fail("Accès refusé.");
        if (order.Status != OrderStatus.Pending)
            return ServiceResult.Fail("Impossible de modifier une commande déjà confirmée.");

        var menu = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == menuItemId);
        if (menu is null || !menu.IsActive || !menu.IsAvailable)
            return ServiceResult.Fail("Ce plat n'est pas disponible (BF-18).");

        var line = order.Items.FirstOrDefault(i => i.MenuItemId == menuItemId);
        if (line is null)
            order.Items.Add(new OrderItem { MenuItemId = menuItemId, Quantity = quantity, UnitPrice = menu.Price }); // prix figé (BF-30)
        else
            line.Quantity += quantity;

        await _db.SaveChangesAsync();
        return ServiceResult.Ok(order.Id);
    }

    public async Task<ServiceResult> RemoveItemAsync(int orderItemId, string userId, IList<string> roles)
    {
        var item = await _db.OrderItems.Include(i => i.Order).FirstOrDefaultAsync(i => i.Id == orderItemId);
        if (item is null) return ServiceResult.Fail("Article introuvable.");
        if (IsServerOnly(roles) && item.Order.ServerId != userId) return ServiceResult.Fail("Accès refusé.");
        if (item.Order.Status != OrderStatus.Pending)
            return ServiceResult.Fail("Un article ne peut être retiré qu'avant la confirmation (BF-26).");

        _db.OrderItems.Remove(item);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok(item.OrderId);
    }

    public async Task<ServiceResult> ChangeStatusAsync(int orderId, OrderStatus newStatus, string userId, IList<string> roles, string? cancelReason = null)
    {
        var order = await _db.Orders
            .Include(o => o.Table).Include(o => o.Items).Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null) return ServiceResult.Fail("Commande introuvable.");

        if (IsServerOnly(roles) && order.ServerId != userId)
            return ServiceResult.Fail("Vous ne pouvez agir que sur vos propres commandes (BF-33).");

        var from = order.Status;
        if (!OrderWorkflow.IsAllowedPath(from, newStatus))
            return ServiceResult.Fail($"Passage de {from} à {newStatus} interdit (BF-29).");
        if (!OrderWorkflow.RoleCanDo(from, newStatus, roles))
            return ServiceResult.Fail("Votre profil n'est pas autorisé à effectuer ce changement.");

        if (newStatus == OrderStatus.Confirmed && !order.Items.Any())
            return ServiceResult.Fail("Une commande doit contenir au moins un article (RG-02).");
        if (newStatus == OrderStatus.Cancelled && string.IsNullOrWhiteSpace(cancelReason))
            return ServiceResult.Fail("Le motif d'annulation est obligatoire (BF-31).");
        if (newStatus == OrderStatus.Completed && order.RemainingAmount > 0)
            return ServiceResult.Fail("La commande n'est pas intégralement payée (RG-08).");

        // BNF-03 : changement d'état + sortie de stock + mouvements = une seule transaction.
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            if (newStatus == OrderStatus.InPreparation)
            {
                var error = await ConsumeStockAsync(order, userId);   // RG-12
                if (error is not null) return ServiceResult.Fail(error);
            }

            order.Status = newStatus;
            if (newStatus == OrderStatus.Cancelled) order.CancelReason = cancelReason!.Trim();
            if (newStatus is OrderStatus.Completed or OrderStatus.Cancelled) ReleaseTable(order);

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok(order.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Fail("Le stock vient d'être modifié par quelqu'un d'autre ; réessayez.");
        }
    }

    public async Task<ServiceResult> AddPaymentAsync(int orderId, decimal amount, PaymentMethod method, string userId)
    {
        var order = await _db.Orders
            .Include(o => o.Table).Include(o => o.Items).Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null) return ServiceResult.Fail("Commande introuvable.");
        if (order.Status is OrderStatus.Pending or OrderStatus.Completed or OrderStatus.Cancelled)
            return ServiceResult.Fail("Cette commande ne peut pas être encaissée dans son état actuel.");
        if (amount <= 0) return ServiceResult.Fail("Le montant doit être supérieur à zéro.");
        if (amount > order.RemainingAmount)
            return ServiceResult.Fail($"Le paiement dépasse le reste à payer ({order.RemainingAmount:0.00}) (RG-09).");

        await using var tx = await _db.Database.BeginTransactionAsync();
        order.Payments.Add(new Payment { Amount = amount, Method = method, UserId = userId, PaidUtc = DateTime.UtcNow });

        // Commande servie et entièrement payée : elle devient Terminée et la table est libérée.
        if (order.Status == OrderStatus.Served && order.RemainingAmount <= 0)
        {
            order.Status = OrderStatus.Completed;
            ReleaseTable(order);
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return ServiceResult.Ok(order.Id);
    }

    // RG-12 / RG-13 : retire les ingrédients de la recette ; refuse tout stock négatif.
    private async Task<string?> ConsumeStockAsync(CustomerOrder order, string userId)
    {
        var menuIds = order.Items.Select(i => i.MenuItemId).Distinct().ToList();
        var recipes = await _db.Recipes.Include(r => r.Items)
            .Where(r => menuIds.Contains(r.MenuItemId)).ToListAsync();

        var needed = new Dictionary<int, decimal>();
        foreach (var line in order.Items)
        {
            var recipe = recipes.FirstOrDefault(r => r.MenuItemId == line.MenuItemId);
            if (recipe is null) continue;
            foreach (var ri in recipe.Items)
                needed[ri.IngredientId] = needed.GetValueOrDefault(ri.IngredientId) + ri.Quantity * line.Quantity;
        }
        if (needed.Count == 0) return null;

        var ids = needed.Keys.ToList();
        var ingredients = await _db.Ingredients.Where(i => ids.Contains(i.Id)).ToListAsync();

        var missing = ingredients
            .Where(i => i.QuantityInStock < needed[i.Id])
            .Select(i => $"{i.Name} (manque {needed[i.Id] - i.QuantityInStock} {i.Unit})")
            .ToList();
        if (missing.Count > 0)
            return "Stock insuffisant : " + string.Join(", ", missing) + " (RG-13).";

        foreach (var ing in ingredients)
        {
            ing.QuantityInStock -= needed[ing.Id];
            _db.StockMovements.Add(new StockMovement
            {
                IngredientId = ing.Id,
                Type = StockMovementType.Out,
                Quantity = needed[ing.Id],
                Reason = $"Commande #{order.Id}",
                UserId = userId,
                DateUtc = DateTime.UtcNow
            });
        }
        return null;
    }

    private static void ReleaseTable(CustomerOrder order)
    {
        if (order.Table.Status != TableStatus.OutOfService)
            order.Table.Status = TableStatus.Available;
    }
}
