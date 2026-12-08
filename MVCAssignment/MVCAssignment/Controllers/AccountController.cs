using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;

namespace MVCAssignment.Controllers;

public class AccountController(DB db, ILogger<AccountController> logger, IHttpClientFactory httpClientFactory, IConfiguration configuration, IWebHostEnvironment environment) : Controller
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
    private const long MaxProfilePhotoBytes = 5 * 1024 * 1024;
    private readonly PasswordHasher<User> passwordHasher = new();

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        SetAuthenticationPageNoCacheHeaders();
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole("Admin")
                ? RedirectToAction("Index", "Admin")
                : RedirectToAction("Index", "Home");

        ViewData["ReturnUrl"] = returnUrl;
        return View(new AccountLoginVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(AccountLoginVM vm, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        SetAuthenticationPageNoCacheHeaders();
        ViewData["ReturnUrl"] = returnUrl;
        if (!await VerifyRecaptchaAsync(cancellationToken))
        {
            ModelState.AddModelError(string.Empty, "Please complete the reCAPTCHA verification.");
            return View(vm);
        }
        if (!ModelState.IsValid) return View(vm);

        var normalizedEmail = vm.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(account => account.Email != null && account.Email.ToUpper() == normalizedEmail, cancellationToken);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(vm);
        }

        var now = DateTime.UtcNow;
        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            var secondsRemaining = Math.Max(1, (int)Math.Ceiling((lockedUntil - now).TotalSeconds));
            ModelState.AddModelError(string.Empty, $"This account is temporarily locked. Try again in {secondsRemaining} seconds.");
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
                ModelState.AddModelError(string.Empty, "Too many failed attempts. This account is locked for one minute.");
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

        var role = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "Member";
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Username ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Role, role),
            new("Username", user.Username ?? string.Empty),
            new("ProfilePic", user.ProfilePic ?? string.Empty)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), new AuthenticationProperties
        {
            IsPersistent = vm.RememberMe,
            ExpiresUtc = DateTimeOffset.UtcNow.Add(vm.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromHours(12)),
            AllowRefresh = true
        });

        TempData["Success"] = "Login successful.";
        if (role == "Admin") return RedirectToAction("Index", "Admin");
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        SetAuthenticationPageNoCacheHeaders();
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole("Admin")
                ? RedirectToAction("Index", "Admin")
                : RedirectToAction("Index", "Home");
        return View(new AccountRegisterVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(AccountRegisterVM vm, CancellationToken cancellationToken = default)
    {
        SetAuthenticationPageNoCacheHeaders();
        if (!await VerifyRecaptchaAsync(cancellationToken))
        {
            ModelState.AddModelError(string.Empty, "Please complete the reCAPTCHA verification.");
            return View(vm);
        }
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        var username = vm.Username.Trim();
        if (await db.Users.AnyAsync(user => user.Email != null && user.Email.ToUpper() == normalizedEmail, cancellationToken))
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");
        if (await db.Users.AnyAsync(user => user.Username == username, cancellationToken))
            ModelState.AddModelError(nameof(vm.Username), "This username is already in use.");
        if (!ModelState.IsValid) return View(vm);

        var user = new User { Username = username, Email = email, Role = "Member", Status = "Active", FailedAttempts = 0 };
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
            ModelState.AddModelError(string.Empty, "We couldn't create your account because of a database error.");
            return View(vm);
        }
        TempData["Success"] = "Your account has been registered.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View(new AccountForgotPasswordVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(AccountForgotPasswordVM vm, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid) return View(vm);
        var normalizedEmail = vm.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(account => account.Email != null && account.Email.ToUpper() == normalizedEmail, cancellationToken);
        if (user is not null)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            user.ResetToken = token;
            user.ResetExpiresAt = DateTime.UtcNow.AddMinutes(30);
            await db.SaveChangesAsync(cancellationToken);
            var resetUrl = Url.Action(nameof(ResetPassword), "Account", new { token }, Request.Scheme, Request.Host.ToString());
            if (!string.IsNullOrWhiteSpace(resetUrl)) await SendPasswordResetEmailAsync(user.Email!, resetUrl, cancellationToken);
        }
        TempData["Info"] = "If an account exists for that email, password reset instructions have been sent.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ResetPassword(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return RedirectToAction(nameof(ForgotPassword));
        return View(new AccountResetPasswordVM { Token = token });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(AccountResetPasswordVM vm, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await db.Users.FirstOrDefaultAsync(account => account.ResetToken == vm.Token && account.ResetExpiresAt != null && account.ResetExpiresAt > DateTime.UtcNow, cancellationToken);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "This password reset link is invalid or has expired.");
            return View(vm);
        }
        user.PasswordHash = passwordHasher.HashPassword(user, vm.Password);
        user.ResetToken = null;
        user.ResetExpiresAt = null;
        user.FailedAttempts = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Your password has been reset.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Details(CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null) return Challenge();
        return View(new AccountDetailsPageVM { UserId = user.UserId, Username = user.Username ?? string.Empty, Email = user.Email ?? string.Empty, Role = user.Role ?? "Member", ProfilePic = user.ProfilePic, Phone = user.Phone });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> UpdateProfile(AccountProfileUpdateVM vm, CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null) return Challenge();
        var phone = (vm.Phone ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(phone))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^[+0-9()\s-]{8,20}$"))
                ModelState.AddModelError(nameof(vm.Phone), "Enter a valid Malaysian mobile number, for example 012-345 6789 or +60 12-345 6789.");
            else
            {
                var compactPhone = System.Text.RegularExpressions.Regex.Replace(phone, @"[()\s-]", string.Empty);
                var digits = compactPhone.StartsWith("+60", StringComparison.Ordinal) ? compactPhone[3..] : compactPhone.StartsWith("60", StringComparison.Ordinal) ? compactPhone[2..] : compactPhone.StartsWith('0') ? compactPhone[1..] : compactPhone;
                if (!System.Text.RegularExpressions.Regex.IsMatch(digits, @"^1[0-9]{8,9}$"))
                    ModelState.AddModelError(nameof(vm.Phone), "Enter a valid Malaysian mobile number with a 01x prefix and 8–9 following digits.");
                else user.Phone = "+60" + digits;
            }
        }
        else user.Phone = null;

        if (vm.ProfilePhoto is not null && vm.ProfilePhoto.Length > 0)
        {
            if (vm.ProfilePhoto.Length > MaxProfilePhotoBytes) ModelState.AddModelError(nameof(vm.ProfilePhoto), "Choose an image smaller than 5 MB.");
            if (string.IsNullOrWhiteSpace(vm.EditedPhotoData)) ModelState.AddModelError(nameof(vm.ProfilePhoto), "Select an image and apply your edits before saving.");
        }
        if (!ModelState.IsValid) return await ReturnDetailsWithErrorsAsync(user, cancellationToken);

        if (vm.ProfilePhoto is { Length: > 0 })
        {
            try
            {
                var base64 = vm.EditedPhotoData!;
                var comma = base64.IndexOf(',');
                if (comma >= 0) base64 = base64[(comma + 1)..];
                var editedBytes = Convert.FromBase64String(base64);
                if (editedBytes.Length > MaxProfilePhotoBytes)
                {
                    ModelState.AddModelError(nameof(vm.ProfilePhoto), "The edited image is too large. Choose a smaller image.");
                    return await ReturnDetailsWithErrorsAsync(user, cancellationToken);
                }
                using var input = new MemoryStream(editedBytes);
                using var image = await Image.LoadAsync(input, cancellationToken);
                image.Mutate(operation => operation.Resize(new ResizeOptions { Size = new Size(512, 512), Mode = ResizeMode.Max }));
                var directory = Path.Combine(environment.WebRootPath, "uploads", "profile-pictures");
                Directory.CreateDirectory(directory);
                var fileName = $"{Guid.NewGuid():N}.jpg";
                await image.SaveAsJpegAsync(Path.Combine(directory, fileName), new JpegEncoder { Quality = 85 }, cancellationToken);
                var previousPhoto = user.ProfilePic;
                user.ProfilePic = $"/uploads/profile-pictures/{fileName}";
                DeleteManagedProfilePhoto(previousPhoto);
            }
            catch (FormatException)
            {
                ModelState.AddModelError(nameof(vm.ProfilePhoto), "The edited image data is invalid. Please select the image again.");
                return await ReturnDetailsWithErrorsAsync(user, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not process profile image for user {UserId}.", user.UserId);
                ModelState.AddModelError(nameof(vm.ProfilePhoto), "The selected file could not be processed as an image.");
                return await ReturnDetailsWithErrorsAsync(user, cancellationToken);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Your account details have been updated.";
        return RedirectToAction(nameof(Details));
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

    private void SetAuthenticationPageNoCacheHeaders()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
    }

    private async Task<User?> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userId, out var id)) return null;
        var user = await db.Users.FirstOrDefaultAsync(account => account.UserId == id, cancellationToken);
        if (user is null) await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return user;
    }

    private async Task<IActionResult> ReturnDetailsWithErrorsAsync(User user, CancellationToken cancellationToken)
    {
        var vm = new AccountDetailsPageVM { UserId = user.UserId, Username = user.Username ?? string.Empty, Email = user.Email ?? string.Empty, Role = user.Role ?? "Member", ProfilePic = user.ProfilePic, Phone = user.Phone };
        return View("Details", vm);
    }

    private void DeleteManagedProfilePhoto(string? relativePath)
    {
        const string prefix = "/uploads/profile-pictures/";
        if (string.IsNullOrWhiteSpace(relativePath) || !relativePath.StartsWith(prefix, StringComparison.Ordinal)) return;
        var fileName = Path.GetFileName(relativePath);
        if (fileName != relativePath[prefix.Length..]) return;
        var path = Path.Combine(environment.WebRootPath, "uploads", "profile-pictures", fileName);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    private async Task<bool> VerifyRecaptchaAsync(CancellationToken cancellationToken)
    {
        var token = Request.Form["g-recaptcha-response"].ToString();
        if (string.IsNullOrWhiteSpace(token)) return false;
        var secretKey = configuration["Recaptcha:SecretKey"] ?? "6LeIxAcTAAAAAGG-vFI1TnRWxMZNFuojJ4WifJWe";
        var client = httpClientFactory.CreateClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["secret"] = secretKey, ["response"] = token, ["remoteip"] = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty });
        try
        {
            using var response = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify", content, cancellationToken);
            if (!response.IsSuccessStatusCode) return false;
            var json = await response.Content.ReadFromJsonAsync<RecaptchaVerifyResponse>(cancellationToken: cancellationToken);
            return json?.Success == true;
        }
        catch (HttpRequestException) { return false; }
    }

    private async Task SendPasswordResetEmailAsync(string recipient, string resetUrl, CancellationToken cancellationToken)
    {
        var smtpHost = configuration["Email:SmtpHost"];
        var smtpPort = configuration.GetValue("Email:SmtpPort", 587);
        var smtpUser = configuration["Email:SmtpUser"];
        var smtpPassword = configuration["Email:SmtpPassword"];
        var sender = configuration["Email:Sender"] ?? smtpUser;
        if (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(smtpUser) || string.IsNullOrWhiteSpace(smtpPassword) || string.IsNullOrWhiteSpace(sender))
        {
            logger.LogWarning("Password reset email was not sent because SMTP settings are incomplete.");
            return;
        }
        using var message = new MailMessage(sender, recipient) { Subject = "Fast Food Menu - Password reset", Body = $"A password reset was requested for your account. Use this link within 30 minutes:\n\n{resetUrl}\n\nIf you did not request this, ignore this email.", IsBodyHtml = false };
        using var smtp = new SmtpClient(smtpHost, smtpPort) { EnableSsl = configuration.GetValue("Email:EnableSsl", true), UseDefaultCredentials = false, Credentials = new NetworkCredential(smtpUser, smtpPassword) };
        await smtp.SendMailAsync(message, cancellationToken);
    }

    private sealed class RecaptchaVerifyResponse { public bool Success { get; set; } }
}
