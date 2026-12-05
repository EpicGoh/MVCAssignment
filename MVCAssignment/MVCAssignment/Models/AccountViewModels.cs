using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MVCAssignment.Models;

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

    [Required(ErrorMessage = "Please complete the reCAPTCHA.")]
    [FromForm(Name = "g-recaptcha-response")]
    public string RecaptchaResponse { get; set; } = string.Empty;

    public string RecaptchaSiteKey { get; set; } = string.Empty;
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

    [Required(ErrorMessage = "Please complete the reCAPTCHA.")]
    [FromForm(Name = "g-recaptcha-response")]
    public string RecaptchaResponse { get; set; } = string.Empty;

    public string RecaptchaSiteKey { get; set; } = string.Empty;
}
