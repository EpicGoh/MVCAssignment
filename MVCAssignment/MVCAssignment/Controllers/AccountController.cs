using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVCAssignment.Models;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;

namespace MVCAssignment.Controllers;

public class AccountController(
    DB db,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : Controller
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
    private readonly PasswordHasher<User> passwordHasher = new();
    private readonly string recaptchaSiteKey = configuration["Recaptcha:SiteKey"] ?? string.Empty;
    private readonly string recaptchaSecretKey = configuration["Recaptcha:SecretKey"] ?? string.Empty;

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new AccountLoginVM { RecaptchaSiteKey = recaptchaSiteKey });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        AccountLoginVM vm,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        vm.RecaptchaSiteKey = recaptchaSiteKey;

        if (!ModelState.IsValid)
            return View(vm);

        if (!await VerifyRecaptchaAsync(vm.RecaptchaResponse, cancellationToken))
        {
            ModelState.AddModelError(string.Empty,
                "reCAPTCHA verification failed. Please try again.");
            return View(vm);
        }

        var email = vm.Email.Trim();
        var user = await db.Users.FirstOrDefaultAsync(
            account => account.Email == email,
            cancellationToken);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(vm);
        }

        var now = DateTime.UtcNow;
        if (user.LockedUntil.HasValue && user.LockedUntil.Value > now)
        {
            var secondsRemaining = Math.Max(1,
                (int)Math.Ceiling((user.LockedUntil.Value - now).TotalSeconds));
            ModelState.AddModelError(string.Empty,
                $"This account is temporarily locked. Try again in {secondsRemaining} seconds.");
            return View(vm);
        }

        if (user.LockedUntil.HasValue && user.LockedUntil.Value <= now)
        {
            user.LockedUntil = null;
            user.FailedAttempts = 0;
        }

        var result = !string.IsNullOrEmpty(user.PasswordHash)
            ? passwordHasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password)
            : PasswordVerificationResult.Failed;

        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedAttempts++;
            if (user.FailedAttempts >= MaxFailedAttempts)
            {
                user.LockedUntil = now.Add(LockoutDuration);
                await db.SaveChangesAsync(cancellationToken);
                ModelState.AddModelError(string.Empty,
                    "Too many failed attempts. This account is locked for one minute.");
            }
            else
            {
                await db.SaveChangesAsync(cancellationToken);
                ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            }

            return View(vm);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = passwordHasher.HashPassword(user, vm.Password);

        user.FailedAttempts = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync(cancellationToken);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Email ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Role, user.Role ?? "Member"),
            new("Username", user.Username ?? string.Empty),
            new("ProfilePic", user.ProfilePic ?? string.Empty)
        };
        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = vm.RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(
                    vm.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromHours(12)),
                AllowRefresh = true
            });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View(new AccountRegisterVM { RecaptchaSiteKey = recaptchaSiteKey });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        AccountRegisterVM vm,
        CancellationToken cancellationToken = default)
    {
        vm.RecaptchaSiteKey = recaptchaSiteKey;

        if (!ModelState.IsValid)
            return View(vm);

        if (!await VerifyRecaptchaAsync(vm.RecaptchaResponse, cancellationToken))
        {
            ModelState.AddModelError(string.Empty,
                "reCAPTCHA verification failed. Please try again.");
            return View(vm);
        }

        var email = vm.Email.Trim();
        var username = vm.Username.Trim();

        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");

        if (await db.Users.AnyAsync(user => user.Username == username, cancellationToken))
            ModelState.AddModelError(nameof(vm.Username), "This username is already in use.");

        if (!ModelState.IsValid)
            return View(vm);

        var user = new User
        {
            Username = username,
            Email = email,
            Role = "Member",
            Status = "Active",
            FailedAttempts = 0
        };
        user.PasswordHash = passwordHasher.HashPassword(user, vm.Password);

        db.Users.Add(user);
        try
        {
            // UserId is an identity primary key in the existing database schema.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty,
                "An account with this email or username already exists. Please try another.");
            return View(vm);
        }

        TempData["Info"] = "Registration successful. Please log in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Details(CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userId, out var id))
            return Challenge();

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(account => account.UserId == id, cancellationToken);

        if (user is null)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        return View(new AccountDetailsVM
        {
            Username = user.Username ?? string.Empty,
            Email = user.Email ?? string.Empty,
            Role = user.Role ?? "Member",
            ProfilePic = user.ProfilePic
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task<bool> VerifyRecaptchaAsync(
        string responseToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(responseToken) ||
            string.IsNullOrWhiteSpace(recaptchaSecretKey))
        {
            return false;
        }

        try
        {
            var client = httpClientFactory.CreateClient();
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = recaptchaSecretKey,
                ["response"] = responseToken
            });
            using var response = await client.PostAsync(
                "https://www.google.com/recaptcha/api/siteverify",
                content,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
                return false;

            var result = await response.Content.ReadFromJsonAsync<RecaptchaVerificationResponse>(
                cancellationToken: cancellationToken);
            return result?.Success == true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private sealed class RecaptchaVerificationResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
