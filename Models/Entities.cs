using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RestoManager.Models;

public class Category
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;
    [StringLength(500)] public string? Description { get; set; }
    public ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();
}

public class MenuItem
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    [StringLength(1000)] public string? Description { get; set; }
    [StringLength(300)] public string? ImagePath { get; set; }
    public decimal Price { get; set; }                 // RG-01 : > 0
    public bool IsAvailable { get; set; } = true;      // BF-17
    public bool IsActive { get; set; } = true;         // RG-11 / BF-19 : désactivé, jamais effacé
    public int PrepMinutes { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}

public class DiningTable
{
    public int Id { get; set; }
    public int Number { get; set; }
    public int Capacity { get; set; }
    [StringLength(100)] public string? Location { get; set; }
    public TableStatus Status { get; set; } = TableStatus.Available;
    public bool IsActive { get; set; } = true;
}

public class Customer
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string FullName { get; set; } = string.Empty;
    [Required, StringLength(30)] public string Phone { get; set; } = string.Empty;
    [StringLength(150)] public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Reservation
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int TableId { get; set; }
    public DiningTable Table { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public int PartySize { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Confirmed;
}

// Nommée CustomerOrder (et table "Orders") pour éviter le mot réservé SQL ORDER.
public class CustomerOrder
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public DiningTable Table { get; set; } = null!;
    public string ServerId { get; set; } = string.Empty;
    public ApplicationUser Server { get; set; } = null!;
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    [StringLength(500)] public string? CancelReason { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    [NotMapped] public decimal Total => Items.Sum(i => i.Quantity * i.UnitPrice);          // RG-03
    [NotMapped] public decimal AmountPaid => Payments.Sum(p => p.Amount);
    [NotMapped] public decimal RemainingAmount => Total - AmountPaid;
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }             // prix figé (BF-30)
}

public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidUtc { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
}

public class Ingredient
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(20)] public string Unit { get; set; } = "kg";
    public decimal QuantityInStock { get; set; }       // RG-13 : jamais < 0
    public decimal AlertThreshold { get; set; }
    [Timestamp] public byte[]? RowVersion { get; set; } // contrôle de concurrence

    [NotMapped] public bool IsLow => QuantityInStock <= AlertThreshold;   // RG-14
}

public class Recipe
{
    public int Id { get; set; }
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public ICollection<RecipeItem> Items { get; set; } = new List<RecipeItem>();
}

public class RecipeItem
{
    public int RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = null!;
    public decimal Quantity { get; set; }
}

public class StockMovement
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = null!;
    public StockMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    [StringLength(300)] public string? Reason { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public DateTime DateUtc { get; set; } = DateTime.UtcNow;
}
