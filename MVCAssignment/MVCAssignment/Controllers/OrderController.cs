using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVCAssignment.Models;

namespace MVCAssignment.Controllers;

[Authorize(Roles = "Member,Admin")]
public class OrderController(DB db, Helper hp) : Controller
{
    private const int MaxQuantity = 10;

    private static readonly string[] OrderStatuses =
    [
        "Pending",
        "Preparing",
        "Ready",
        "Completed",
        "Cancelled"
    ];

    // GET: Order/Checkout
    // Show the dummy payment page before creating order and payment records.
    [HttpGet]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> Checkout(
        CancellationToken cancellationToken)
    {
        var cart = hp.GetCart();

        if (cart.Count == 0)
            return RedirectToAction("ShoppingCart", "Cart");

        var m = await db.FoodItems
            .AsNoTracking()
            .Where(item => cart.Keys.Contains(item.Id!))
            .ToListAsync(cancellationToken);

        if (m.Count != cart.Count)
        {
            TempData["Error"] = "One or more food items in your cart are unavailable.";
            return RedirectToAction("ShoppingCart", "Cart");
        }

        ViewBag.Cart = cart;
        ViewBag.Total = m.Sum(item => item.Price * cart[item.Id!]);

        return View(m);
    }

    // POST: Order/MakePayment
    // The dummy payment button creates the order/payment and deducts stock.
    [HttpPost]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> MakePayment(
        string orderType = "Takeout",
        CancellationToken cancellationToken = default)
    {
        if (orderType is not ("Eat-in" or "Takeout"))
            return BadRequest("Order type must be Eat-in or Takeout.");

        if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            return Challenge();
        }

        var cart = hp.GetCart();

        if (cart.Count == 0)
            return RedirectToAction("ShoppingCart", "Cart");

        if (cart.Values.Any(quantity => quantity < 1 || quantity > MaxQuantity))
        {
            TempData["Error"] = "Each item quantity must be between 1 and 10.";
            return RedirectToAction("ShoppingCart", "Cart");
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        var products = await db.FoodItems
            .Where(item => cart.Keys.Contains(item.Id!))
            .ToListAsync(cancellationToken);

        if (products.Count != cart.Count)
        {
            await transaction.RollbackAsync(cancellationToken);
            TempData["Error"] = "One or more food items in your cart are unavailable.";
            return RedirectToAction("ShoppingCart", "Cart");
        }

        var user = await db.Users.FirstOrDefaultAsync(
            account => account.UserId == userId &&
                       account.Role == "Member" &&
                       account.Status == "Active",
            cancellationToken);

        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Forbid();
        }

        // Deduct the ordered quantities without checking the current stock level.
        foreach (var (foodItemId, quantity) in cart)
        {
            await db.FoodItems
                .Where(item => item.Id == foodItemId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        item => item.StockQty,
                        item => item.StockQty - quantity),
                    cancellationToken);
        }

        var order = new Order
        {
            UserId = user.UserId,
            User = user,
            QueueNumber =
                (await db.Orders.MaxAsync(
                    existingOrder => (int?)existingOrder.QueueNumber,
                    cancellationToken) ?? 0) + 1,
            OrderType = orderType,
            OrderStatus = "Pending",
            OrderDate = DateTime.UtcNow,
            TotalAmount = products.Sum(
                item => item.Price * cart[item.Id!]),
            Payment = null!
        };

        foreach (var (foodItemId, quantity) in cart)
        {
            var product = products.Single(item => item.Id == foodItemId);

            order.Items.Add(new OrderFoodItem
            {
                FoodItemId = product.Id,
                FoodItem = product,
                Quantity = quantity,
                UnitPrice = product.Price
            });
        }

        var payment = new Payment
        {
            Order = order,
            PaymentMethod = "Dummy",
            PaymentStatus = "Paid",
            PaymentDate = DateTime.UtcNow
        };

        order.Payment = payment;
        db.Orders.Add(order);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        hp.SetCart();

        return RedirectToAction(
            nameof(OrderComplete),
            new { id = order.OrderId });
    }

    // GET: Order/OrderComplete
    [HttpGet]
    [Authorize(Roles = "Member")]
    public async Task<IActionResult> OrderComplete(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        var order = await db.Orders
            .AsNoTracking()
            .Include(record => record.Items)
            .ThenInclude(item => item.FoodItem)
            .Include(record => record.Payment)
            .FirstOrDefaultAsync(
                record => record.OrderId == id &&
                          record.UserId == userId,
                cancellationToken);

        if (order is null)
            return NotFound();

        ViewBag.Id = order.OrderId;
        return View(order);
    }

    // GET: Order/Order
    // Members see their own orders; admins can see all orders.
    [HttpGet]
    public async Task<IActionResult> Order(
        string? status,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(status) &&
            !OrderStatuses.Contains(status))
        {
            return BadRequest();
        }

        var m = db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .ThenInclude(item => item.FoodItem)
            .Include(order => order.Payment)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            if (!TryGetUserId(out var userId))
                return Challenge();

            m = m.Where(order => order.UserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(status))
            m = m.Where(order => order.OrderStatus == status);

        ViewBag.Status = status;

        var orders = await m
            .OrderByDescending(order => order.OrderDate)
            .ToListAsync(cancellationToken);

        // AJAX request from the filter script: send only the list
        if (Request.IsAjax()) return PartialView("_OrderList", orders);

        // Normal request: send the full page
        return View("Index", orders);
    }

    // GET: Order/OrderDetail
    [HttpGet]
    public async Task<IActionResult> OrderDetail(
        int id,
        CancellationToken cancellationToken)
    {
        var m = db.Orders
            .AsNoTracking()
            .Include(order => order.User)
            .Include(order => order.Items)
            .ThenInclude(item => item.FoodItem)
            .Include(order => order.Payment)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            if (!TryGetUserId(out var userId))
                return Challenge();

            m = m.Where(order => order.UserId == userId);
        }

        var order = await m.FirstOrDefaultAsync(
            record => record.OrderId == id,
            cancellationToken);

        if (order is null)
            return RedirectToAction(nameof(Order));

        return View(order);
    }

    // POST: Order/UpdateStatus
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStatus(
        OrderStatusUpdateVM vm,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid ||
            !OrderStatuses.Contains(vm.OrderStatus))
        {
            return BadRequest("Choose a valid order status.");
        }

        var order = await db.Orders.FirstOrDefaultAsync(
            record => record.OrderId == vm.OrderId,
            cancellationToken);

        if (order is null)
            return NotFound();

        order.OrderStatus = vm.OrderStatus;
        await db.SaveChangesAsync(cancellationToken);

        return RedirectToAction(
            nameof(OrderDetail),
            new { id = order.OrderId });
    }

    private bool TryGetUserId(out int userId) =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
}