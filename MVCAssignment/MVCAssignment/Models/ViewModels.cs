using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.IO;

namespace MVCAssignment.Models;

#nullable enable

// Account view models ---------------------------------------------------------

public class AccountDetailsVM
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? ProfilePic { get; set; }
}

public class AccountLoginVM
{
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}


public class AccountDetailsPageVM
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Member";
    public string? ProfilePic { get; set; }
    public string? Phone { get; set; }
}

public class AccountProfileUpdateVM
{
    [RegularExpression(@"^[+0-9()\s-]{8,20}$", ErrorMessage = "Enter a valid Malaysian mobile number.")]
    public string? Phone { get; set; }

    public IFormFile? ProfilePhoto { get; set; }
    public string? EditedPhotoData { get; set; }
}

public class AccountChangePasswordVM
{
    [Required]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters.")]
    [RegularExpression(@"^\S{8,100}$", ErrorMessage = "Password must be at least 8 characters and contain no spaces.")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class AccountRegisterVM
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "Use letters, numbers, and underscores only.")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    [RegularExpression(@"^\S{8,100}$", ErrorMessage = "Password must be at least 8 characters and contain no spaces.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string RecaptchaResponse { get; set; } = string.Empty;
    public string RecaptchaSiteKey { get; set; } = string.Empty;
}


public class AccountForgotPasswordVM
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    [System.ComponentModel.DataAnnotations.StringLength(254)]
    public string Email { get; set; } = string.Empty;
}

public class AccountResetPasswordVM
{
    [System.ComponentModel.DataAnnotations.Required]
    public string Token { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 8)]
    [System.ComponentModel.DataAnnotations.RegularExpression(@"^\S{8,100}$", ErrorMessage = "Password must be at least 8 characters and contain no spaces.")]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class AccountMaintenanceRowVM
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Role { get; set; } = "Member";
    public string Status { get; set; } = "Active";
    public string? ProfilePic { get; set; }
}

public class AdminAccountCreateVM
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "Use letters, numbers, and underscores only.")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters.")]
    [RegularExpression(@"^\S{8,100}$", ErrorMessage = "Password must be at least 8 characters and contain no spaces.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}


// Category View Models -------------------------------------------------------

public class CategoryInsertVM
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    [Display(Name = "Category Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class CategoryUpdateVM
{
    public string OriginalId { get; set; } = string.Empty;

    [Required]
    [StringLength(4)]
    [RegularExpression(@"C\d{3}", ErrorMessage = "Use an ID such as C001.")]
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; }
}

// Food Item View Models ------------------------------------------------------

public class FoodItemInsertVM
{
    [Required]
    [StringLength(4)]
    [RegularExpression(@"F\d{3}", ErrorMessage = "Use an ID such as F001.")]
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(4)]
    [RegularExpression(@"C\d{3}", ErrorMessage = "Select a valid category.")]
    public string CategoryId { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required]
    [Range(typeof(decimal), "0.01", "9999.99", ErrorMessage = "Price must be between 0.01 and 9999.99.")]
    public decimal Price { get; set; }

    [Range(0, 999999, ErrorMessage = "Stock quantity must be between 0 and 999999.")]
    public int StockQty { get; set; }

    [AllowedImageFiles]
    public List<IFormFile> Photos { get; set; } = new();

    public List<CategoryOptionVM> Categories { get; set; } = new();
}

public class FoodItemPhotoEditVM
{
    public int PhotoId { get; set; }
    public string ImagePath { get; set; } = string.Empty;
}

public class FoodItemUpdateVM
{
    [Required]
    [StringLength(4)]
    [RegularExpression(@"F\d{3}", ErrorMessage = "Use an ID such as F001.")]
    public string Id { get; set; } = string.Empty;

    [Required]
    [StringLength(4)]
    [RegularExpression(@"C\d{3}", ErrorMessage = "Select a valid category.")]
    public string CategoryId { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required]
    [Range(typeof(decimal), "0.01", "9999.99", ErrorMessage = "Price must be between 0.01 and 9999.99.")]
    public decimal Price { get; set; }

    [Range(0, 999999, ErrorMessage = "Stock quantity must be between 0 and 999999.")]
    public int StockQty { get; set; }

    public List<string> ExistingPhotoPaths { get; set; } = new();

    [AllowedImageFiles]
    public List<IFormFile>? Photos { get; set; } = new();

    public List<CategoryOptionVM> Categories { get; set; } = new();
    public List<FoodItemPhotoEditVM> ExistingPhotos { get; set; } = [];
}

public class CategoryOptionVM
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

// User View Models -----------------------------------------------------------

public class UserRegisterVM
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "Use letters, numbers, and underscores only.")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    [RegularExpression(@"^\+?[0-9\s()\-]{7,20}$", ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 8)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$", ErrorMessage = "Password needs an uppercase letter, lowercase letter, number, and symbol.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class UserUpdateVM
{
    public int UserId { get; set; }

    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9_]+$")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    [RegularExpression(@"^\+?[0-9\s()\-]{7,20}$")]
    public string? Phone { get; set; }

    [Required]
    [RegularExpression(@"^(Admin|Member)$", ErrorMessage = "Role must be Admin or Member.")]
    public string Role { get; set; } = "Member";

    [Required]
    [RegularExpression(@"^(Active|Inactive|Locked)$", ErrorMessage = "Status must be Active, Inactive, or Locked.")]
    public string Status { get; set; } = "Active";

    [AllowedImageFiles(MaxFiles = 1)]
    public List<IFormFile> ProfilePhoto { get; set; } = new();
}

public class UserLoginVM
{
    [Required]
    public string UsernameOrEmail { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

// Order View Models ----------------------------------------------------------

public class OrderCreateVM
{
    [Required]
    [RegularExpression(@"^(Eat-in|Takeout)$", ErrorMessage = "Order type must be Eat-in or Takeout.")]
    public string OrderType { get; set; } = string.Empty;

    [Required]
    [MinLength(1, ErrorMessage = "Add at least one food item.")]
    public List<OrderFoodItemCreateVM> Items { get; set; } = new();
}

public class OrderFoodItemCreateVM
{
    [Required]
    [StringLength(4)]
    [RegularExpression(@"F\d{3}", ErrorMessage = "Invalid food item.")]
    public string FoodItemId { get; set; } = string.Empty;

    [Range(1, 10, ErrorMessage = "Quantity must be between 1 and 10.")]
    public int Quantity { get; set; }

    [StringLength(50, ErrorMessage = "Notes can be at most 50 characters.")]
    public string? Modifiers { get; set; }
}

public class OrderStatusUpdateVM
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a valid order.")]
    public int OrderId { get; set; }

    [Required]
    [RegularExpression(@"^(Preparing|Ready|Completed)$", ErrorMessage = "Order status must be Preparing, Ready, or Completed.")]
    public string OrderStatus { get; set; } = string.Empty;
}

// Payment View Models --------------------------------------------------------

public class PaymentCreateVM
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a valid order.")]
    public int OrderId { get; set; }

    [Required]
    [RegularExpression(@"^(Cash|Card|E-Wallet)$", ErrorMessage = "Payment method must be Cash, Card, or E-Wallet.")]
    public string PaymentMethod { get; set; } = string.Empty;
}

public class PaymentDetailsVM
{
    public int PaymentId { get; set; }
    public int OrderId { get; set; }

    [Required]
    [RegularExpression(@"^(Cash|Card|E-Wallet)$", ErrorMessage = "Payment method must be Cash, Card, or E-Wallet.")]
    public string PaymentMethod { get; set; } = string.Empty;

    [Required]
    [RegularExpression(@"^(Pending|Paid|Failed)$", ErrorMessage = "Payment status must be Pending, Paid, or Failed.")]
    public string PaymentStatus { get; set; } = string.Empty;

    public DateTime? PaymentDate { get; set; }
}

// Food Catalog View Models ---------------------------------------------------

public class FoodCatalogVM : IValidatableObject
{
    [StringLength(100)]
    public string? Search { get; set; }

    [StringLength(4)]
    [RegularExpression(@"C\d{3}", ErrorMessage = "Invalid category.")]
    public string? CategoryId { get; set; }

    [Range(typeof(decimal), "0", "9999.99")]
    public decimal? MinPrice { get; set; }

    [Range(typeof(decimal), "0", "9999.99")]
    public decimal? MaxPrice { get; set; }

    [RegularExpression(@"^(name|price|newest)$", ErrorMessage = "Sort must be name, price, or newest.")]
    public string SortBy { get; set; } = "name";

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    public int TotalItems { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalItems / PageSize) : 0;
    public List<CategoryOptionVM> Categories { get; set; } = new();
    public List<FoodCatalogItemVM> Items { get; set; } = new();
    public List<FoodCatalogItemVM> TopSelling { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinPrice.HasValue && MaxPrice.HasValue && MinPrice.Value > MaxPrice.Value)
            yield return new ValidationResult("Minimum price cannot be greater than maximum price.", new[] { nameof(MinPrice), nameof(MaxPrice) });
    }
}

public class FoodCatalogItemVM
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? PrimaryPhotoPath { get; set; }
}

public class TopSellingFoodVM
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? PrimaryPhotoPath { get; set; }
    public int QuantitySold { get; set; }

    public int StockQty { get; set; }
}

// Cart View Models -----------------------------------------------------------

public class CartItem
{
    public required FoodItem FoodItem { get; set; }
    public int Quantity { get; set; }
    public decimal Subtotal { get; set; }
    public string? Modifiers { get; set; }
    public int MaxAllowed { get; set; }
}

// Photo-file validation ------------------------------------------------------

public sealed class AllowedImageFilesAttribute : ValidationAttribute
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public int MaxFiles { get; set; } = 5;
    public int MaxFileSizeMB { get; set; } = 5;

    public AllowedImageFilesAttribute()
    {
        ErrorMessage = "Upload valid JPG, JPEG, PNG, or WEBP images within the file size limit.";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not IEnumerable<IFormFile> files)
            return ValidationResult.Success;

        var uploadedFiles = files.Where(file => file is not null && file.Length > 0).ToList();
        if (uploadedFiles.Count > MaxFiles)
            return new ValidationResult($"Upload no more than {MaxFiles} image file(s).");

        var maxBytes = (long)MaxFileSizeMB * 1024 * 1024;
        foreach (var file in uploadedFiles)
        {
            if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
                return new ValidationResult("Only JPG, JPEG, PNG, and WEBP images are allowed.");
            if (file.Length > maxBytes)
                return new ValidationResult($"Each image must be no larger than {MaxFileSizeMB} MB.");
        }

        return ValidationResult.Success;
    }
}
