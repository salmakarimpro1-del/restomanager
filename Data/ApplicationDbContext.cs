using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RestoManager.Models;

namespace RestoManager.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<DiningTable> DiningTables => Set<DiningTable>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeItem> RecipeItems => Set<RecipeItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        var ns = typeof(Category).Namespace;
        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(e => e.ClrType.Namespace == ns)
                     .SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        b.Entity<Category>().HasIndex(c => c.Name).IsUnique();

        b.Entity<MenuItem>(e =>
        {
            e.Property(m => m.Price).HasPrecision(10, 2);
            e.ToTable(t => t.HasCheckConstraint("CK_MenuItems_Price", "[Price] > 0"));
        });

        b.Entity<DiningTable>(e =>
        {
            e.HasIndex(t => t.Number).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_DiningTables_Capacity", "[Capacity] > 0"));
        });

        b.Entity<Reservation>(e =>
        {
            e.HasIndex(r => new { r.TableId, r.StartUtc });
            e.ToTable(t => t.HasCheckConstraint("CK_Reservations_Dates", "[EndUtc] > [StartUtc]"));
        });

        b.Entity<CustomerOrder>(e =>
        {
            e.ToTable("Orders");
            e.HasIndex(o => o.TableId).IsUnique().HasFilter("[Status] < 5");
        });

        b.Entity<OrderItem>(e =>
        {
            e.Property(i => i.UnitPrice).HasPrecision(10, 2);
            e.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0"));
        });

        b.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(10, 2);
            e.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0"));
        });

        b.Entity<Ingredient>(e =>
        {
            e.HasIndex(i => i.Name).IsUnique();
            e.Property(i => i.QuantityInStock).HasPrecision(12, 3);
            e.Property(i => i.AlertThreshold).HasPrecision(12, 3);
            e.ToTable(t => t.HasCheckConstraint("CK_Ingredients_Stock", "[QuantityInStock] >= 0"));
        });

        b.Entity<Recipe>().HasIndex(r => r.MenuItemId).IsUnique();

        b.Entity<RecipeItem>(e =>
        {
            e.HasKey(ri => new { ri.RecipeId, ri.IngredientId });
            e.Property(ri => ri.Quantity).HasPrecision(12, 3);
            e.HasOne(ri => ri.Recipe).WithMany(r => r.Items)
                .HasForeignKey(ri => ri.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StockMovement>().Property(m => m.Quantity).HasPrecision(12, 3);
    }
}