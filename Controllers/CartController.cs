using System.Globalization;
using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using LaGilap.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize]
    public class CartController : Controller
    {
        // A student can have at most this many orders in progress
        public const int MaxActiveOrders = 2;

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
                // Orders in progress come first, so older ones can still be seen and cancelled
                .OrderBy(o => o.Status == OrderStatus.Confirmed
                           || o.Status == OrderStatus.Preparing
                           || o.Status == OrderStatus.ReadyForPickup ? 0 : 1)
                .ThenByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.ActiveOrders = activeOrders;
            return View(pendingOrders);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productId, int quantity = 1)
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
                existingItem.Quantity += quantity;
                existingItem.UnitPrice = product.Price;
            }
            else
            {
                _context.OrderItems.Add(new OrderItem
                {
                    OrderId = order.OrderId,
                    ProductId = product.ProductId,
                    Quantity = quantity,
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
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(int orderItemId)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var item = await _context.OrderItems
                .Include(i => i.Order)
                .FirstOrDefaultAsync(i => i.OrderItemId == orderItemId
                    && i.Order!.StudentId == studentId
                    && i.Order.Status == OrderStatus.Pending); // only items still in the cart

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

        // FR-019 / AC-017: only an offered pickup slot is accepted, checked on the server
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(int orderId, string? pickupTime)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var order = await _context.Orders
                .Include(o => o.Items)
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.StudentId == studentId && o.Status == OrderStatus.Pending);

            if (order == null || !order.Items.Any())
            {
                return RedirectToAction(nameof(Index));
            }

            // Pending is only a cart, so it does not count toward the limit
            var activeCount = await _context.Orders.CountAsync(o =>
                o.StudentId == studentId &&
                (o.Status == OrderStatus.Confirmed
                 || o.Status == OrderStatus.Preparing
                 || o.Status == OrderStatus.ReadyForPickup));

            if (activeCount >= MaxActiveOrders)
            {
                TempData["CartError"] = $"You already have {activeCount} active orders. Pick up or cancel one before placing another.";
                return RedirectToAction(nameof(Index));
            }

            if (order.Stall == null
                || !DateTime.TryParseExact(pickupTime, "yyyy-MM-dd'T'HH:mm",
                       CultureInfo.InvariantCulture, DateTimeStyles.None, out var chosen)
                || !PickupSlots.IsValid(order.Stall, chosen, PickupSlots.ManilaNow()))
            {
                TempData["CartError"] = "Please choose an available pickup time for this stall.";
                return RedirectToAction(nameof(Index));
            }

            order.PickupTime = chosen;
            order.TotalAmount = order.Items.Sum(i => i.Quantity * i.UnitPrice);
            order.Status = OrderStatus.Confirmed;
            order.CreatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["CartMessage"] = $@"Order #{order.OrderId} placed! Sent to the stall for pickup preparation.";
            return RedirectToAction(nameof(Index));
        }

        // Students can cancel their own order until the stall starts preparing it
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int orderId)
        {
            var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            // Checked and updated in one step, in case the stall starts preparing at the same moment
            var cancelled = await _context.Orders
                .Where(o => o.OrderId == orderId
                         && o.StudentId == studentId
                         && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled));

            if (cancelled == 1)
                TempData["CartMessage"] = $"Order #{orderId} was cancelled.";
            else
                TempData["CartError"] = "This order can no longer be cancelled.";

            return RedirectToAction(nameof(Index));
        }
    }
}