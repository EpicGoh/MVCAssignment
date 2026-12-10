using MVCAssignment.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;

namespace MVCAssignment.Controllers;

public class CategoryController(DB db) : Controller
{
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(
    string? search,
    string sort = "name",
    int page = 1,
    int pageSize = 10,
    CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Categories
            .AsNoTracking()
            .Where(category => category.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(category => category.Name.Contains(term));
        }

        query = (sort ?? "name").ToLowerInvariant() switch
        {
            "id" => query.OrderBy(category => category.Id),
            "id_desc" => query.OrderByDescending(category => category.Id),

            "name_desc" => query.OrderByDescending(category => category.Name),
            "name" => query.OrderBy(category => category.Name),

            "description" => query.OrderBy(category => category.Description),
            "description_desc" =>
                query.OrderByDescending(category => category.Description),

            "newest" => query.OrderByDescending(category => category.CreatedAt),
            _ => query.OrderBy(category => category.Name)
        };

        var total = await query.CountAsync(cancellationToken);

        var categories = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        if (IsAjaxRequest())
        {
            return Json(new
            {
                items = categories,
                page,
                pageSize,
                totalItems = total,
                totalPages = (int)Math.Ceiling((double)total / pageSize)
            });
        }

        return View(categories);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public IActionResult Create() => View(new CategoryInsertVM());

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(
    CategoryInsertVM vm,
    CancellationToken cancellationToken)
    {
        var name = vm.Name?.Trim();

        if (!string.IsNullOrWhiteSpace(name))
        {
            var duplicateName = await db.Categories.AnyAsync(
                category => category.Name == name,
                cancellationToken);

            if (duplicateName)
            {
                ModelState.AddModelError(
                    nameof(vm.Name),
                    "This category name already exists.");
            }
        }

        if (!ModelState.IsValid)
            return View(vm);

        var newId = await GenerateCategoryIdAsync(cancellationToken);

        if (newId is null)
        {
            ModelState.AddModelError(
                string.Empty,
                "No more category IDs are available.");

            return View(vm);
        }

        db.Categories.Add(new Category
        {
            Id = newId,
            Name = name!,
            Description = vm.Description?.Trim(),
            IsActive = vm.IsActive,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> GenerateCategoryIdAsync(
    CancellationToken cancellationToken)
    {
        var ids = await db.Categories
            .AsNoTracking()
            .Select(category => category.Id)
            .ToListAsync(cancellationToken);

        var highestNumber = ids
            .Where(id =>
                id.Length == 4 &&
                id.StartsWith("C", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(id[1..], out _))
            .Select(id => int.Parse(id[1..]))
            .DefaultIfEmpty(0)
            .Max();

        var nextNumber = highestNumber + 1;

        if (nextNumber > 999)
            return null;

        return $"C{nextNumber:000}";
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(
    string id,
    CancellationToken cancellationToken)
{
    var category = await db.Categories
        .AsNoTracking()
        .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    if (category is null)
        return NotFound();

    return View(new CategoryUpdateVM
    {
        OriginalId = category.Id,
        Id = category.Id,
        Name = category.Name,
        Description = category.Description,
        IsActive = category.IsActive
    });
}

[HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(
    string id,
    CategoryUpdateVM vm,
    CancellationToken cancellationToken)
{
    // The URL and hidden OriginalId must identify the category being edited.
    if (id != vm.OriginalId)
        return BadRequest();

    var oldCategory = await db.Categories
        .FirstOrDefaultAsync(c => c.Id == vm.OriginalId, cancellationToken);

    if (oldCategory is null)
        return NotFound();

    // Ignore the current category when checking whether the new ID is taken.
    var idAlreadyUsed = await db.Categories.AnyAsync(
        c => c.Id == vm.Id && c.Id != vm.OriginalId,
        cancellationToken);

    if (idAlreadyUsed)
        ModelState.AddModelError(nameof(vm.Id), "This category ID is already in use.");

    var nameAlreadyUsed = await db.Categories.AnyAsync(
        c => c.Name == vm.Name && c.Id != vm.OriginalId,
        cancellationToken);

    if (nameAlreadyUsed)
        ModelState.AddModelError(nameof(vm.Name), "This category name is already in use.");

    if (!ModelState.IsValid)
        return View(vm);

    var newId = vm.Id.Trim();
    var changingId = !string.Equals(
        oldCategory.Id,
        newId,
        StringComparison.Ordinal);

    if (!changingId)
    {
        oldCategory.Name = vm.Name.Trim();
        oldCategory.Description = vm.Description?.Trim();
        oldCategory.IsActive = vm.IsActive;
        oldCategory.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    await using var transaction =
        await db.Database.BeginTransactionAsync(cancellationToken);

    try
    {
        // Temporarily free the unique category-name index, if configured.
        oldCategory.Name = $"__moving_{Guid.NewGuid():N}";
        await db.SaveChangesAsync(cancellationToken);

        var replacement = new Category
        {
            Id = newId,
            Name = vm.Name.Trim(),
            Description = vm.Description?.Trim(),
            IsActive = vm.IsActive,
            CreatedAt = oldCategory.CreatedAt,
            UpdatedAt = DateTime.UtcNow
        };

        db.Categories.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);

        // Keep food items linked to the category after its ID changes.
        var relatedFoodItems = await db.FoodItems
            .Where(item => item.CategoryId == vm.OriginalId)
            .ToListAsync(cancellationToken);

        foreach (var item in relatedFoodItems)
            item.CategoryId = newId;

        await db.SaveChangesAsync(cancellationToken);

        db.Categories.Remove(oldCategory);
        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }
    catch
    {
        await transaction.RollbackAsync(cancellationToken);
        throw;
    }
}

[HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CheckId(
    string id,
    string originalId,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(id))
        return Json(new { available = false });

    var available = !await db.Categories.AnyAsync(
        c => c.Id == id && c.Id != originalId,
        cancellationToken);

    return Json(new { available });
}

    // Soft-delete: keeps existing food-item references valid.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string id,
        CancellationToken cancellationToken)
    {
        var category = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (category is null)
            return NotFound();

        category.IsActive = false;
        category.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    private bool IsAjaxRequest() =>
        Request.Headers["X-Requested-With"] == "XMLHttpRequest";
}