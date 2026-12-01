using MVCAssignment.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MVCAssignment.Controllers;

public class FoodCatalogController(DB db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        FoodCatalogVM vm,
        CancellationToken cancellationToken)
    {
        vm.Page = Math.Max(1, vm.Page);
        vm.PageSize = Math.Clamp(vm.PageSize, 1, 100);

        var query = db.FoodItems
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Photos)
            .Where(item => item.StockQty > 0 && item.Category.IsActive);

        if (!string.IsNullOrWhiteSpace(vm.Search))
        {
            var term = vm.Search.Trim();
            query = query.Where(item =>
                item.Name.Contains(term) ||
                (item.Description != null && item.Description.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(vm.CategoryId))
            query = query.Where(item => item.CategoryId == vm.CategoryId);

        if (vm.MinPrice.HasValue)
            query = query.Where(item => item.Price >= vm.MinPrice.Value);

        if (vm.MaxPrice.HasValue)
            query = query.Where(item => item.Price <= vm.MaxPrice.Value);

        query = vm.SortBy.ToLowerInvariant() switch
        {
            "price" => query.OrderBy(item => item.Price),
            "price_desc" => query.OrderByDescending(item => item.Price),
            "newest" => query.OrderByDescending(item => item.CreatedAt),
            _ => query.OrderBy(item => item.Name)
        };

        vm.TotalItems = await query.CountAsync(cancellationToken);

        vm.Items = await query
            .Skip((vm.Page - 1) * vm.PageSize)
            .Take(vm.PageSize)
            .Select(item => new FoodCatalogItemVM
            {
                Id = item.Id,
                Name = item.Name,
                Description = item.Description,
                CategoryName = item.Category.Name,
                Price = item.Price,
                PrimaryPhotoPath = item.Photos
                    .OrderByDescending(photo => photo.IsPrimary)
                    .ThenBy(photo => photo.DisplayOrder)
                    .Select(photo => photo.ImagePath)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        vm.Categories = await db.Categories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryOptionVM
            {
                Id = category.Id,
                Name = category.Name
            })
            .ToListAsync(cancellationToken);

        // Top-selling is derived from the order lines created by the ordering module.
        var sales = await db.OrderFoodItems
            .Where(orderItem => orderItem.Order.OrderStatus != "Cancelled")
            .GroupBy(orderItem => orderItem.FoodItemId)
            .Select(group => new
            {
                FoodItemId = group.Key,
                QuantitySold = group.Sum(item => item.Quantity)
            })
            .OrderByDescending(item => item.QuantitySold)
            .Take(5)
            .ToListAsync(cancellationToken);

        var topIds = sales.Select(sale => sale.FoodItemId).ToList();

        var topItems = await db.FoodItems
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Photos)
            .Where(item =>
                topIds.Contains(item.Id) &&
                item.StockQty > 0 &&
                item.Category.IsActive)
            .ToListAsync(cancellationToken);

        var topById = topItems.ToDictionary(item => item.Id);

        vm.TopSelling = sales
            .Where(sale => topById.ContainsKey(sale.FoodItemId))
            .Select(sale =>
            {
                var item = topById[sale.FoodItemId];

                return new FoodCatalogItemVM
                {
                    Id = item.Id,
                    Name = item.Name,
                    Description = item.Description,
                    CategoryName = item.Category.Name,
                    Price = item.Price,
                    PrimaryPhotoPath = item.Photos
                        .OrderByDescending(photo => photo.IsPrimary)
                        .ThenBy(photo => photo.DisplayOrder)
                        .Select(photo => photo.ImagePath)
                        .FirstOrDefault()
                };
            })
            .ToList();

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new
            {
                items = vm.Items,
                page = vm.Page,
                pageSize = vm.PageSize,
                totalItems = vm.TotalItems,
                totalPages = vm.TotalPages
            });
        }

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        string id,
        CancellationToken cancellationToken)
    {
        var item = await db.FoodItems
            .AsNoTracking()
            .Include(foodItem => foodItem.Category)
            .Include(foodItem => foodItem.Photos)
            .FirstOrDefaultAsync(
                foodItem => foodItem.Id == id &&
                            foodItem.StockQty > 0 &&
                            foodItem.Category.IsActive,
                cancellationToken);

        if (item is null)
            return NotFound();

        return View(item);
    }
}