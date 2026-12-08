using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Owner")]
    public class OwnerController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OwnerController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult StallInfo()
        {
            return View();
        }

        public IActionResult CreateMenu()
        {
            return View();
        }

        public IActionResult EditMenu(int id)
        {
            return View();
        }

        public IActionResult DeleteMenu(int id)
        {
            return View();
        }

        // FR-024: Order Completion - Stall owner marks an order as collected/paid and completed
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkCompleted(int orderId, string? returnUrl = null)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var order = await _context.Orders
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.Stall != null && o.Stall.OwnerId == ownerId);

            if (order == null) return NotFound();

            if (order.Status != OrderStatus.ReadyForPickup)
            {
                TempData["Error"] = "Only orders that are Ready for Pickup can be marked as paid and completed.";
                return Redirect(returnUrl ?? Url.Action(nameof(Index))!);
            }

            order.IsPaid = true;
            order.PaidAt = DateTime.UtcNow;
            order.Status = OrderStatus.Completed;

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Order #{order.OrderId} marked as Paid and Completed.";
            return Redirect(returnUrl ?? Url.Action(nameof(Index))!);
        }
    }
}