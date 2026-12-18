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
    [Authorize(Roles = "Student")]
    public class CartController : Controller
    {
        // A student can have at most this many orders in progress
        public const int MaxActiveOrders = 2;

        // Most of one item a student can order at a time
        public const int MaxQuantity = 100;

        private readonly ApplicationDbContext _context;

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Check if the student is verified
        private async Task<bool> IsVerifiedStudentAsync()
        {
            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(studentId))
                return false;

            var latestRequest = await _context.StudentVerifications
                .AsNoTracking()
                .Where(v => v.UserId == studentId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();

            return latestRequest?.Status ==
                VerificationStatus.Approved;
        }

        private async Task<bool> IsOrderableStallAsync(Stall? stall)
        {
            if (stall == null || !stall.IsActive) return false;
            if (!stall.IsStudentLatag) return stall.StallNumber.HasValue;

            var latest = await _context.StudentVerifications.AsNoTracking()
                .Where(v => v.UserId == stall.OwnerId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();
            return latest?.Status == VerificationStatus.Approved;
        }

        // View pickup cart
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!await IsVerifiedStudentAsync())
            {
                return RedirectToAction(
                    "Verification", "Account");
            }

            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var pendingOrders = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o =>
                    o.StudentId == studentId &&
                    o.Status == OrderStatus.Pending)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var activeOrders = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Review)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o => o.StudentId == studentId && o.Status != OrderStatus.Pending)
                .OrderBy(o => o.Status == OrderStatus.Confirmed
                            || o.Status == OrderStatus.Preparing
                            || o.Status == OrderStatus.ReadyForPickup ? 0 : 1)
                .ThenByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.ActiveOrders = activeOrders;

            return View(pendingOrders);
        }

        // Add product to cart
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(
            int productId, int quantity = 1, string? returnUrl = null)
        {
            if (!await IsVerifiedStudentAsync())
            {
                return RedirectToAction(
                    "Verification", "Account");
            }

            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(studentId))
            {
                return RedirectToAction("Login", "Account");
            }

            var product = await _context.Products
                .Include(p => p.Stall)
                .FirstOrDefaultAsync(p =>
                    p.ProductId == productId);

            if (product == null ||
                !product.IsAvailable ||
                !await IsOrderableStallAsync(product.Stall))
            {
                TempData["CartError"] = "This product is no longer available for ordering.";
                return RedirectToAction(nameof(Index));
            }

            quantity = Math.Clamp(quantity, 1, MaxQuantity);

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

            var existingItem = order.Items
                .FirstOrDefault(i =>
                    i.ProductId == product.ProductId);

            if (existingItem != null)
            {
                existingItem.Quantity = Math.Min(existingItem.Quantity + quantity, MaxQuantity);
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

            order.TotalAmount = await _context.OrderItems
                .Where(i => i.OrderId == order.OrderId)
                .SumAsync(i => i.Quantity * i.UnitPrice);

            await _context.SaveChangesAsync();

            TempData["CartMessage"] =
                $"Added {quantity}x \"{product.ProductName}\" to your pickup cart.";

            // Stay on the menu so the student can keep browsing
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Details", "Stalls", new { id = product.StallId });
        }

        // Change the quantity of an item still in the cart
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(
            int orderItemId, int quantity)
        {
            if (!await IsVerifiedStudentAsync())
            {
                return RedirectToAction(
                    "Verification", "Account");
            }

            if (quantity < 1)
            {
                return await RemoveItem(orderItemId);
            }

            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var item = await _context.OrderItems
                .Include(i => i.Order)
                .FirstOrDefaultAsync(i =>
                    i.OrderItemId == orderItemId &&
                    i.Order!.StudentId == studentId &&
                    i.Order.Status == OrderStatus.Pending);

            if (item != null && item.Order != null)
            {
                item.Quantity = Math.Min(quantity, MaxQuantity);

                await _context.SaveChangesAsync();

                item.Order.TotalAmount = await _context.OrderItems
                    .Where(i => i.OrderId == item.OrderId)
                    .SumAsync(i => i.Quantity * i.UnitPrice);

                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // Remove product from cart
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(
            int orderItemId)
        {
            if (!await IsVerifiedStudentAsync())
            {
                return RedirectToAction(
                    "Verification", "Account");
            }

            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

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

                var remaining = await _context.OrderItems
                    .Where(i => i.OrderId == orderId)
                    .ToListAsync();

                if (!remaining.Any())
                {
                    _context.Orders.Remove(item.Order);
                }
                else
                {
                    item.Order.TotalAmount =
                        remaining.Sum(i =>
                            i.Quantity * i.UnitPrice);
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // FR-019 / AC-017: Validate the selected pickup slot
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(
            int orderId, string? pickupTime)
        {
            // Only verified students can place orders
            if (!await IsVerifiedStudentAsync())
            {
                return RedirectToAction(
                    "Verification", "Account");
            }

            var studentId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var order = await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o =>
                    o.OrderId == orderId &&
                    o.StudentId == studentId &&
                    o.Status == OrderStatus.Pending);

            if (order == null || !order.Items.Any())
            {
                return RedirectToAction(nameof(Index));
            }

            if (!await IsOrderableStallAsync(order.Stall) ||
                order.Items.Any(i => i.Product == null ||
                    !i.Product.IsAvailable || i.Product.StallId != order.StallId))
            {
                TempData["CartError"] = "Some items are no longer available. Please update your cart.";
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
                TempData["CartError"] =
                    "Please choose an available pickup time for this stall.";

                return RedirectToAction(nameof(Index));
            }

            foreach (var item in order.Items)
                item.UnitPrice = item.Product!.Price;

            order.PickupTime = chosen;

            order.TotalAmount = order.Items
                .Sum(i => i.Quantity * i.UnitPrice);

            order.Status = OrderStatus.Confirmed;
            order.CreatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["CartMessage"] =
                $"Order #{order.OrderId} placed! Sent to the stall for pickup preparation.";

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
