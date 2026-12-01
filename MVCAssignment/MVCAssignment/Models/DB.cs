using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace MVCAssignment.Models;
public class DB(DbContextOptions<DB> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<FoodItem> FoodItems { get; set; }
    public DbSet<FoodItemPhoto> FoodItemPhotos { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderFoodItem> OrderFoodItems { get; set; }
    public DbSet<Payment> Payments { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(user => user.Username)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(user => user.Email)
            .IsUnique();

        modelBuilder.Entity<Category>()
            .HasIndex(category => category.Name)
            .IsUnique();

        modelBuilder.Entity<FoodItem>()
            .Property(foodItem => foodItem.Price)
            .HasPrecision(6, 2);

        modelBuilder.Entity<Order>()
            .Property(order => order.TotalAmount)
            .HasPrecision(10, 2);

        modelBuilder.Entity<OrderFoodItem>()
            .Property(item => item.UnitPrice)
            .HasPrecision(6, 2);

        // A category can have many food items.
        modelBuilder.Entity<FoodItem>()
            .HasOne(item => item.Category)
            .WithMany(category => category.FoodItems)
            .HasForeignKey(item => item.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // A food item can have many photos.
        modelBuilder.Entity<FoodItemPhoto>()
            .HasOne(photo => photo.FoodItem)
            .WithMany(item => item.Photos)
            .HasForeignKey(photo => photo.FoodItemId)
            .OnDelete(DeleteBehavior.Cascade);

        // A user can place many orders.
        modelBuilder.Entity<Order>()
            .HasOne(order => order.User)
            .WithMany(user => user.Orders)
            .HasForeignKey(order => order.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // An order contains many order-food-item rows.
        modelBuilder.Entity<OrderFoodItem>()
            .HasOne(item => item.Order)
            .WithMany(order => order.Items)
            .HasForeignKey(item => item.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // A food item can appear in many order-food-item rows.
        modelBuilder.Entity<OrderFoodItem>()
            .HasOne(item => item.FoodItem)
            .WithMany(foodItem => foodItem.OrderItems)
            .HasForeignKey(item => item.FoodItemId)
            .OnDelete(DeleteBehavior.Restrict);

        // Each order has at most one payment.
        modelBuilder.Entity<Payment>()
            .HasOne(payment => payment.Order)
            .WithOne(order => order.Payment)
            .HasForeignKey<Payment>(payment => payment.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        base.OnModelCreating(modelBuilder);

        

    }
}

// Entity Classes -------------------------------------------------------------

public class User
{
    [Key]
    public int UserId { get; set; }

    [MaxLength(50)]
    public string? Username { get; set; }

    // Store a securely generated password hash, never a plain-text password.
    [MaxLength(255)]
    public string? PasswordHash { get; set; }

    [MaxLength(254)]
    public string? Email { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(20)]
    public string? Role { get; set; }

    [MaxLength(255)]
    public string? ProfilePic { get; set; }

    [MaxLength(255)]
    public string? ResetToken { get; set; }

    public DateTime? ResetExpiresAt { get; set; }

    [MaxLength(20)]
    public string? Status { get; set; }

    public int FailedAttempts { get; set; }

    public DateTime? LockedUntil { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

public class Category
{
    [Key, MaxLength(4)]
    public string? Id { get; set; }

    [MaxLength(100)]
    public string? Name { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<FoodItem> FoodItems { get; set; } = new List<FoodItem>();
}

public class FoodItem
{
    [Key, MaxLength(4)]
    public string? Id { get; set; }

    [MaxLength(4)]
    public string? CategoryId { get; set; }

    [MaxLength(100)]
    public string? Name { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Precision(6, 2)]
    public decimal Price { get; set; }

    [Range(0, 999999)]
    public int StockQty{ get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public required Category Category { get; set; }

    public ICollection<FoodItemPhoto> Photos { get; set; }
        = new List<FoodItemPhoto>();

    public ICollection<OrderFoodItem> OrderItems { get; set; }
        = new List<OrderFoodItem>();
}

public class FoodItemPhoto
{
    [Key]
    public int PhotoId { get; set; }

    [Required, MaxLength(4)]
    public string? FoodItemId { get; set; }

    [Required, MaxLength(255)]
    public string? ImagePath { get; set; }

    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public FoodItem? FoodItem { get; set; }
}

public class Order
{
    [Key]
    public int OrderId { get; set; }

    public int UserId { get; set; }

    public int QueueNumber { get; set; }

    [MaxLength(20)]
    public string? OrderType { get; set; }

    [MaxLength(20)]
    public string? OrderStatus { get; set; }

    [Precision(10, 2)]
    public decimal TotalAmount { get; set; }

    public DateTime OrderDate { get; set; } = DateTime.UtcNow;

    public required User User { get; set; }

    public ICollection<OrderFoodItem> Items { get; set; }
        = new List<OrderFoodItem>();

    public required Payment Payment { get; set; }
}

public class OrderFoodItem
{
    [Key]
    public int OrderFoodItemId { get; set; }

    public int OrderId { get; set; }

    [MaxLength(4)]
    public string? FoodItemId { get; set; }

    public int Quantity { get; set; }

    [Precision(6, 2)]
    public decimal UnitPrice { get; set; }

    [MaxLength(500)]
    public string? Modifiers { get; set; }

    public Order? Order { get; set; }

    public FoodItem? FoodItem { get; set; }
}

public class Payment
{
    [Key]
    public int PaymentId { get; set; }

    public int OrderId { get; set; }

    [MaxLength(30)]
    public string? PaymentMethod { get; set; }

    [MaxLength(20)]
    public string? PaymentStatus { get; set; }

    public DateTime? PaymentDate { get; set; }

    public required Order Order { get; set; }
}