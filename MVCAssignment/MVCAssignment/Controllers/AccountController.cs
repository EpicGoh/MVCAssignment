using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;

namespace MVCAssignment.Controllers;

public class AccountController(DB db, ILogger<AccountController> logger) : Controller
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
    private readonly PasswordHasher<User> passwordHasher = new();

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new AccountLoginVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        AccountLoginVM vm,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        ModelState.Remove(nameof(vm.RecaptchaResponse));
        if (!ModelState.IsValid)
            return View(vm);

        var normalizedEmail = vm.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(
            account => account.Email != null && account.Email.ToUpper() == normalizedEmail,
            cancellationToken);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(vm);
        }

        var now = DateTime.UtcNow;
        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            var secondsRemaining = Math.Max(1,
                (int)Math.Ceiling((lockedUntil - now).TotalSeconds));
            ModelState.AddModelError(string.Empty,
                $"This account is temporarily locked. Try again in {secondsRemaining} seconds.");
            return View(vm);
        }

        if (user.LockedUntil.HasValue)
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

        var role = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase)
            ? "Admin"
            : "Member";
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Username ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Role, role),
            new("Username", user.Username ?? string.Empty),
            new("ProfilePic", user.ProfilePic ?? string.Empty)
        };
        var identity = new ClaimsIdentity(claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = vm.RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(
                    vm.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromHours(12)),
                AllowRefresh = true
            });

        TempData["Success"] = "Login successful.";

        if (role == "Admin")
            return RedirectToAction("Index", "Admin");

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register() => View(new AccountRegisterVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        AccountRegisterVM vm,
        CancellationToken cancellationToken = default)
    {
        ModelState.Remove(nameof(vm.RecaptchaResponse));
        if (!ModelState.IsValid)
            return View(vm);

        var email = vm.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        var username = vm.Username.Trim();

        if (await db.Users.AnyAsync(
                user => user.Email != null && user.Email.ToUpper() == normalizedEmail,
                cancellationToken))
        {
            ModelState.AddModelError(nameof(vm.Email),
                "An account with this email already exists.");
        }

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
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not insert a new account for email {Email}.", email);
            db.Entry(user).State = EntityState.Detached;
            ModelState.AddModelError(string.Empty,
                "We couldn't create your account because of a database error. Please try again or contact support.");
            return View(vm);
        }

        TempData["Success"] = "Your account has been registered. You can now log in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Details(CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userId, out var id))
            return Challenge();

        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(account => account.UserId == id, cancellationToken);

        if (user is null)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        return View(new AccountDetailsVM
        {
            UserId = user.UserId,
            Username = user.Username ?? string.Empty,
            Email = user.Email ?? string.Empty,
            Role = user.Role ?? "Member",
            ProfilePic = user.ProfilePic
        });
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "You have been logged out.";
        return RedirectToAction("Index", "Home");
    }
}
