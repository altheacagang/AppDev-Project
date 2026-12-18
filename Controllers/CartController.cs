using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize]
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var pendingOrders = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o => o.StudentId == studentId && o.Status == OrderStatus.Pending)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var activeOrders = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o => o.StudentId == studentId && o.Status != OrderStatus.Pending)
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.ActiveOrders = activeOrders;
            return View(pendingOrders);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productId, int quantity = 1, string? returnUrl = null)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(studentId))
            {
                return RedirectToAction("Login", "Account");
            }

            var product = await _context.Products
                .Include(p => p.Stall)
                .FirstOrDefaultAsync(p => p.ProductId == productId);

            if (product == null || !product.IsAvailable)
            {
                return RedirectToAction("Index", "Stalls");
            }

            if (quantity < 1) quantity = 1;

            // Find or create a Pending cart Order for this student + stall
            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o =>
                    o.StudentId == studentId &&
                    o.StallId == product.StallId &&
                    o.Status == OrderStatus.Pending);

            if (order == null)
            {
                order = new Order
                {
                    StudentId = studentId,
                    StallId = product.StallId,
                    PickupTime = DateTime.Now.AddMinutes(15),
                    TotalAmount = 0m,
                    Status = OrderStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();
            }

            var existingItem = order.Items.FirstOrDefault(i => i.ProductId == product.ProductId);
            if (existingItem != null)
            {
                existingItem.Quantity = Math.Min(existingItem.Quantity + quantity, 100);
                existingItem.UnitPrice = product.Price;
            }
            else
            {
                _context.OrderItems.Add(new OrderItem
                {
                    OrderId = order.OrderId,
                    ProductId = product.ProductId,
                    Quantity = Math.Min(quantity, 100),
                    UnitPrice = product.Price
                });
            }

            await _context.SaveChangesAsync();

            // Recalculate total
            order.TotalAmount = await _context.OrderItems
                .Where(i => i.OrderId == order.OrderId)
                .SumAsync(i => i.Quantity * i.UnitPrice);

            await _context.SaveChangesAsync();

            TempData["CartMessage"] = $@"Added {quantity}x ""{product.ProductName}"" to your pickup cart.";

            // Stay on the menu so the student can keep browsing
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Details", "Stalls", new { id = product.StallId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int orderItemId, int quantity)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var item = await _context.OrderItems
                .Include(i => i.Order)
                .FirstOrDefaultAsync(i =>
                    i.OrderItemId == orderItemId &&
                    i.Order!.StudentId == studentId &&
                    i.Order.Status == OrderStatus.Pending);

            if (item != null && item.Order != null)
            {
                if (quantity < 1)
                {
                    var orderId = item.OrderId;
                    _context.OrderItems.Remove(item);
                    await _context.SaveChangesAsync();

                    var remaining = await _context.OrderItems.Where(i => i.OrderId == orderId).ToListAsync();
                    if (!remaining.Any())
                    {
                        _context.Orders.Remove(item.Order);
                    }
                    else
                    {
                        item.Order.TotalAmount = remaining.Sum(i => i.Quantity * i.UnitPrice);
                    }
                }
                else
                {
                    item.Quantity = Math.Min(quantity, 100);
                    await _context.SaveChangesAsync();

                    item.Order.TotalAmount = await _context.OrderItems
                        .Where(i => i.OrderId == item.OrderId)
                        .SumAsync(i => i.Quantity * i.UnitPrice);
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(int orderItemId)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var item = await _context.OrderItems
                .Include(i => i.Order)
                .FirstOrDefaultAsync(i => i.OrderItemId == orderItemId && i.Order!.StudentId == studentId);

            if (item != null && item.Order != null)
            {
                var orderId = item.OrderId;
                _context.OrderItems.Remove(item);
                await _context.SaveChangesAsync();

                var remaining = await _context.OrderItems.Where(i => i.OrderId == orderId).ToListAsync();
                if (!remaining.Any())
                {
                    _context.Orders.Remove(item.Order);
                }
                else
                {
                    item.Order.TotalAmount = remaining.Sum(i => i.Quantity * i.UnitPrice);
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(int orderId, string? pickupTime)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.StudentId == studentId && o.Status == OrderStatus.Pending);

            if (order == null || !order.Items.Any())
            {
                return RedirectToAction(nameof(Index));
            }

            if (TimeSpan.TryParse(pickupTime, out var parsedTime))
            {
                order.PickupTime = DateTime.Today.Add(parsedTime);
            }
            else
            {
                order.PickupTime = DateTime.Now.AddMinutes(15);
            }

            order.TotalAmount = order.Items.Sum(i => i.Quantity * i.UnitPrice);
            order.Status = OrderStatus.Confirmed;
            order.CreatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["CartMessage"] = $@"Order #{order.OrderId} placed! Sent to the stall for pickup preparation.";
            return RedirectToAction(nameof(Index));
        }
    }
}