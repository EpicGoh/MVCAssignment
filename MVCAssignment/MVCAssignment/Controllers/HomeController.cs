using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVCAssignment.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MVCAssignment.Controllers;
[Authorize(Policy = "NotAdmin")]
public class HomeController(DB db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? categoryId,
        string sort = "name",
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.FoodItems
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Photos)
            .Where(item => item.Category != null && item.Category.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item =>
                item.Name != null &&
                (item.Name.Contains(term) ||
                 (item.Description != null && item.Description.Contains(term))));
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
            query = query.Where(item => item.CategoryId == categoryId);

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(item => item.Name),
            "price" => query.OrderBy(item => item.Price),
            "price_desc" => query.OrderByDescending(item => item.Price),
            "newest" => query.OrderByDescending(item => item.CreatedAt),
            _ => query.OrderBy(item => item.Name)
        };

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.Description,
                item.CategoryId,
                CategoryName = item.Category.Name,
                item.Price,
                item.StockQty,
                PrimaryPhoto = item.Photos
                    .OrderByDescending(photo => photo.IsPrimary)
                    .ThenBy(photo => photo.DisplayOrder)
                    .Select(photo => photo.ImagePath)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var categories = await db.Categories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new { category.Id, category.Name })
            .ToListAsync(cancellationToken);

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new
            {
                items,
                categories,
                page,
                pageSize,
                totalItems,
                totalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            });
        }

        return View();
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
                            foodItem.Category.IsActive,
                cancellationToken);

        if (item is null)
            return NotFound();

        return View(item);
    }

    [HttpGet]
    public async Task<IActionResult> TopSelling(
    string sort = "sales_desc",
    CancellationToken cancellationToken = default)
    {
        var sales = await (
            from orderItem in db.OrderFoodItems.AsNoTracking()
            join order in db.Orders.AsNoTracking()
                on orderItem.OrderId equals order.OrderId
            join food in db.FoodItems.AsNoTracking()
                on orderItem.FoodItemId equals food.Id
            where orderItem.FoodItemId != null &&
                  food.Category != null &&
                  food.Category.IsActive
            group orderItem by orderItem.FoodItemId into foodSales
            select new
            {
                FoodItemId = foodSales.Key!,
                QuantitySold = foodSales.Sum(item => item.Quantity)
            })
            .OrderByDescending(sale => sale.QuantitySold)
            .ThenBy(sale => sale.FoodItemId)
            .Take(5)
            .ToListAsync(cancellationToken);

        var foodIds = sales.Select(sale => sale.FoodItemId).ToList();

        var foods = await db.FoodItems
            .AsNoTracking()
            .Where(food =>
                foodIds.Contains(food.Id!) &&
                food.Category != null &&
                food.Category.IsActive)
            .Select(food => new TopSellingFoodVM
            {
                Id = food.Id!,
                Name = food.Name ?? string.Empty,
                CategoryName = food.Category.Name ?? string.Empty,
                Price = food.Price,
                StockQty = food.StockQty,
                PrimaryPhotoPath = food.Photos
                    .OrderByDescending(photo => photo.IsPrimary)
                    .ThenBy(photo => photo.DisplayOrder)
                    .Select(photo => photo.ImagePath)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var foodsById = foods.ToDictionary(food => food.Id);

        var topSelling = sales
            .Where(sale => foodsById.ContainsKey(sale.FoodItemId))
            .Select(sale =>
            {
                var food = foodsById[sale.FoodItemId];
                food.QuantitySold = sale.QuantitySold;
                return food;
            });

        topSelling = (sort ?? "sales_desc").ToLowerInvariant() switch
        {
            "food" => topSelling.OrderBy(food => food.Name),
            "food_desc" => topSelling.OrderByDescending(food => food.Name),
            "category" => topSelling.OrderBy(food => food.CategoryName),
            "category_desc" => topSelling.OrderByDescending(food => food.CategoryName),
            "price" => topSelling.OrderBy(food => food.Price),
            "price_desc" => topSelling.OrderByDescending(food => food.Price),
            "sales" => topSelling.OrderBy(food => food.QuantitySold),
            "sales_desc" => topSelling.OrderByDescending(food => food.QuantitySold),
            _ => topSelling.OrderByDescending(food => food.QuantitySold)
        };

        var result = topSelling.ToList();

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new
            {
                items = result.Select(food => new
                {
                    food.Id,
                    food.Name,
                    food.CategoryName,
                    food.Price,
                    food.QuantitySold,
                    food.StockQty,
                    food.PrimaryPhotoPath
                })
            });
        }

        return View(result);
    }

}
