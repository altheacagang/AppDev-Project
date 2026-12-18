
using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Student")]
    public class CartController : Controller
    {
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
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o =>
                    o.StudentId == studentId &&
                    o.Status != OrderStatus.Pending)
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.ActiveOrders = activeOrders;

            return View(pendingOrders);
        }

        // Add product to cart
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(
            int productId, int quantity = 1)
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
                product.Stall?.IsActive != true)
            {
                return RedirectToAction("Index", "Stalls");
            }

            if (quantity < 1)
                quantity = 1;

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

            order.TotalAmount = await _context.OrderItems
                .Where(i => i.OrderId == order.OrderId)
                .SumAsync(i => i.Quantity * i.UnitPrice);

            await _context.SaveChangesAsync();

            TempData["CartMessage"] =
                $"Added {quantity}x \"{product.ProductName}\" to your pickup cart.";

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
                .FirstOrDefaultAsync(i =>
                    i.OrderItemId == orderItemId &&
                    i.Order!.StudentId == studentId &&
                    i.Order.Status == OrderStatus.Pending);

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

        // Place order
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(
            int orderId, string? pickupTime)
        {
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
                .FirstOrDefaultAsync(o =>
                    o.OrderId == orderId &&
                    o.StudentId == studentId &&
                    o.Status == OrderStatus.Pending);

            if (order == null || !order.Items.Any())
            {
                return RedirectToAction(nameof(Index));
            }

            if (TimeSpan.TryParse(
                pickupTime, out var parsedTime))
            {
                order.PickupTime =
                    DateTime.Today.Add(parsedTime);
            }
            else
            {
                order.PickupTime =
                    DateTime.Now.AddMinutes(15);
            }

            order.TotalAmount = order.Items
                .Sum(i => i.Quantity * i.UnitPrice);

            order.Status = OrderStatus.Confirmed;
            order.CreatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["CartMessage"] =
                $"Order #{order.OrderId} placed! Sent to the stall for pickup preparation.";

            return RedirectToAction(nameof(Index));
        }
    }
}
