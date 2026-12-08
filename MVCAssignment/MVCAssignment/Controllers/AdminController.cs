using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MVCAssignment.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController(DB db) : Controller
{
    private readonly PasswordHasher<User> passwordHasher = new();

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string sort = "username", string direction = "asc", int page = 1, int pageSize = 10, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 100);
        var query = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(user =>
                (user.Username != null && user.Username.Contains(term)) ||
                (user.Email != null && user.Email.Contains(term)) ||
                (user.Phone != null && user.Phone.Contains(term)) ||
                user.UserId.ToString().Contains(term) ||
                (user.Role != null && user.Role.Contains(term)) ||
                (user.Status != null && user.Status.Contains(term)));
        }

        var descending = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
        query = (sort.ToLowerInvariant(), descending) switch
        {
            ("userid", false) => query.OrderBy(user => user.UserId),
            ("userid", true) => query.OrderByDescending(user => user.UserId),
            ("email", false) => query.OrderBy(user => user.Email),
            ("email", true) => query.OrderByDescending(user => user.Email),
            ("phone", false) => query.OrderBy(user => user.Phone),
            ("phone", true) => query.OrderByDescending(user => user.Phone),
            ("role", false) => query.OrderBy(user => user.Role),
            ("role", true) => query.OrderByDescending(user => user.Role),
            ("status", false) => query.OrderBy(user => user.Status),
            ("status", true) => query.OrderByDescending(user => user.Status),
            ("username", true) => query.OrderByDescending(user => user.Username),
            ("username", false) => query.OrderBy(user => user.Username),
            _ => query.OrderBy(user => user.Username)
        };

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(user => new AccountMaintenanceRowVM
            {
                UserId = user.UserId,
                Username = user.Username ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Phone = user.Phone,
                Role = user.Role ?? "Member",
                Status = user.Status ?? "Active",
                ProfilePic = user.ProfilePic
            }).ToListAsync(cancellationToken);

        if (IsAjaxRequest())
            return Json(new { items, page, pageSize, totalItems, totalPages = (int)Math.Ceiling((double)totalItems / pageSize) });

        return View(items);
    }

    [HttpGet]
    public IActionResult Create() => View(new AdminAccountCreateVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminAccountCreateVM vm, CancellationToken cancellationToken)
    {
        var email = vm.Email?.Trim() ?? string.Empty;
        var username = vm.Username?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(email) && await db.Users.AnyAsync(user => user.Email != null && user.Email.ToUpper() == email.ToUpper(), cancellationToken))
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");
        if (!string.IsNullOrWhiteSpace(username) && await db.Users.AnyAsync(user => user.Username == username, cancellationToken))
            ModelState.AddModelError(nameof(vm.Username), "This username is already in use.");
        if (!ModelState.IsValid) return View(vm);

        var account = new User
        {
            Username = username,
            Email = email,
            Role = "Admin",
            Status = "Active",
            FailedAttempts = 0
        };
        account.PasswordHash = passwordHasher.HashPassword(account, vm.Password);
        db.Users.Add(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(account).State = EntityState.Detached;
            ModelState.AddModelError(string.Empty, "The admin account could not be created. Check that the username and email are unique.");
            return View(vm);
        }

        TempData["Success"] = "Admin account created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBlock(int id, CancellationToken cancellationToken)
    {
        var account = await db.Users.FirstOrDefaultAsync(user => user.UserId == id, cancellationToken);
        if (account is null) return NotFound();

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isBlocked = string.Equals(account.Status, "Blocked", StringComparison.OrdinalIgnoreCase);
        if (!isBlocked && int.TryParse(currentUserId, out var signedInId) && signedInId == account.UserId)
        {
            TempData["Error"] = "You cannot block the admin account you are currently using.";
            return RedirectToAction(nameof(Index));
        }

        if (!isBlocked && string.Equals(account.Role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var activeAdmins = await db.Users.CountAsync(user => user.Role == "Admin" && user.Status != "Blocked", cancellationToken);
            if (activeAdmins <= 1)
            {
                TempData["Error"] = "The last active admin account cannot be blocked.";
                return RedirectToAction(nameof(Index));
            }
        }

        if (isBlocked)
        {
            account.Status = "Active";
            account.LockedUntil = null;
            account.FailedAttempts = 0;
            TempData["Success"] = "Account unblocked.";
        }
        else
        {
            account.Status = "Blocked";
            // Login checks this persisted lockout timestamp before verifying a password.
            account.LockedUntil = DateTime.MaxValue;
            TempData["Success"] = "Account blocked from logging in.";
        }

        await db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private bool IsAjaxRequest() => string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
}
