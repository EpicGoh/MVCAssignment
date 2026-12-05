using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVCAssignment.Models;
using System.Globalization;

namespace MVCAssignment.Controllers;

public class AccountController(
    DB db,
    IDataProtectionProvider dataProtectionProvider) : Controller
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
    private readonly IDataProtector captchaProtector =
        dataProtectionProvider.CreateProtector("MVCAssignment.Account.Captcha.v1");
    private readonly IDataProtector accountCookieProtector =
        dataProtectionProvider.CreateProtector("MVCAssignment.Account.Cookie.v1");
    private readonly PasswordHasher<User> passwordHasher = new();

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        var vm = new AccountLoginVM();
        SetCaptcha(vm);
        ViewData["ReturnUrl"] = returnUrl;
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        AccountLoginVM vm,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        ValidateCaptcha(vm.CaptchaAnswer, vm.CaptchaToken);

        if (!ModelState.IsValid)
        {
            SetCaptcha(vm);
            return View(vm);
        }

        var email = vm.Email.Trim();
        var user = await db.Users.FirstOrDefaultAsync(
            account => account.Email == email,
            cancellationToken);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            SetCaptcha(vm);
            return View(vm);
        }

        var now = DateTime.UtcNow;
        if (user.LockedUntil.HasValue && user.LockedUntil.Value > now)
        {
            var secondsRemaining = Math.Max(1, (int)Math.Ceiling((user.LockedUntil.Value - now).TotalSeconds));
            ModelState.AddModelError(string.Empty,
                $"This account is temporarily locked. Try again in {secondsRemaining} seconds.");
            SetCaptcha(vm);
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

            SetCaptcha(vm);
            return View(vm);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, vm.Password);
        }

        user.FailedAttempts = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync(cancellationToken);

        // The app does not currently register ASP.NET Core authentication middleware.
        // Issue a protected account cookie here without changing existing startup code.
        var cookieData = string.Join("|",
            user.UserId.ToString(CultureInfo.InvariantCulture),
            user.Role ?? "Member",
            DateTimeOffset.UtcNow.Add(vm.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromHours(12)).ToUnixTimeSeconds()
                .ToString(CultureInfo.InvariantCulture));
        Response.Cookies.Append("MVCAssignment.Account", accountCookieProtector.Protect(cookieData),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Expires = vm.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : null
            });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        var vm = new AccountRegisterVM();
        SetCaptcha(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        AccountRegisterVM vm,
        CancellationToken cancellationToken = default)
    {
        ValidateCaptcha(vm.CaptchaAnswer, vm.CaptchaToken);

        var email = vm.Email.Trim();
        var username = vm.Username.Trim();

        if (ModelState.IsValid && await db.Users.AnyAsync(
                user => user.Email == email,
                cancellationToken))
        {
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");
        }

        if (ModelState.IsValid && await db.Users.AnyAsync(
                user => user.Username == username,
                cancellationToken))
        {
            ModelState.AddModelError(nameof(vm.Username), "This username is already in use.");
        }

        if (!ModelState.IsValid)
        {
            SetCaptcha(vm);
            return View(vm);
        }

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
            SetCaptcha(vm);
            return View(vm);
        }

        TempData["Info"] = "Registration successful. Please log in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("MVCAssignment.Account");
        return RedirectToAction("Index", "Home");
    }

    private void ValidateCaptcha(string? answer, string? token)
    {
        try
        {
            var payload = captchaProtector.Unprotect(token ?? string.Empty).Split('|');
            if (payload.Length != 2 ||
                !long.TryParse(payload[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expiresAt) ||
                expiresAt < DateTimeOffset.UtcNow.ToUnixTimeSeconds() ||
                !int.TryParse(payload[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expected) ||
                !int.TryParse(answer, NumberStyles.Integer, CultureInfo.InvariantCulture, out var actual) ||
                expected != actual)
            {
                ModelState.AddModelError(nameof(AccountLoginVM.CaptchaAnswer),
                    "CAPTCHA answer is incorrect or expired. Please try again.");
            }
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            ModelState.AddModelError(nameof(AccountLoginVM.CaptchaAnswer),
                "CAPTCHA answer is incorrect or expired. Please try again.");
        }
    }

    private void SetCaptcha(AccountLoginVM vm) => SetCaptchaCore(vm);
    private void SetCaptcha(AccountRegisterVM vm) => SetCaptchaCore(vm);

    private void SetCaptchaCore(dynamic vm)
    {
        var first = Random.Shared.Next(1, 10);
        var second = Random.Shared.Next(1, 10);
        vm.CaptchaQuestion = $"What is {first} + {second}?";
        vm.CaptchaToken = captchaProtector.Protect(
            $"{first + second}|{DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()}");
        vm.CaptchaAnswer = string.Empty;
    }
}
