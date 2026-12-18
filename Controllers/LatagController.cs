using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    public class LatagController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LatagController(ApplicationDbContext context)
        {
            _context = context;
        }

        private async Task<bool> CanManageLatagAsync()
        {
            if (!User.IsInRole("Owner")) return false;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return false;

            var ownsLatag = await _context.Stalls.AsNoTracking()
                .AnyAsync(s => s.OwnerId == userId && s.IsStudentLatag && s.IsActive);
            if (!ownsLatag) return false;

            var verification = await _context.StudentVerifications.AsNoTracking()
                .Where(v => v.UserId == userId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();

            return verification?.Status == VerificationStatus.Approved;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            ViewBag.CanPostLatag = await CanManageLatagAsync();
            var now = DateTime.UtcNow;

            var items = await _context.Latags.AsNoTracking()
                .Include(l => l.Stall)
                .Include(l => l.PostedBy)
                .Include(l => l.Product)
                .Where(l => l.Stall != null && l.Stall.IsActive &&
                    l.Stall.IsStudentLatag && l.PostedById == l.Stall.OwnerId &&
                    l.Product != null && l.Product.IsAvailable &&
                    l.Product.StallId == l.StallId &&
                    (l.ExpiresAt == null || l.ExpiresAt > now))
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();

            ViewBag.StallImageIds = await _context.StallImages.AsNoTracking()
                .Select(i => i.StallId).ToListAsync();

            return View("Latag", items);
        }

        [AllowAnonymous]
        public Task<IActionResult> Latag() => Index();

        [Authorize(Roles = "Owner")]
        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            if (!await CanManageLatagAsync()) return Forbid();
            return RedirectToAction("Index", "Owner");
        }

        [Authorize(Roles = "Owner")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!await CanManageLatagAsync()) return Forbid();
            return RedirectToAction("Index", "Owner");
        }

        // Legacy form: use the unified dashboard instead of creating
        // a separate post without an orderable Product record.
        [Authorize(Roles = "Owner")]
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string? Title)
        {
            if (!await CanManageLatagAsync()) return Forbid();
            TempData["StatusMessage"] = "Use Add Item in your seller dashboard to publish products.";
            return RedirectToAction("Index", "Owner");
        }

        [Authorize(Roles = "Owner,Admin")]
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.Latags.Include(l => l.Stall)
                .FirstOrDefaultAsync(l => l.LatagId == id);
            if (item == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!await CanManageLatagAsync() || item.PostedById != userId ||
                    item.Stall?.OwnerId != userId) return Forbid();
            }

            // Product-backed posts are managed through the product menu.
            if (item.ProductId.HasValue)
            {
                if (User.IsInRole("Admin")) return Forbid();
                TempData["StatusMessage"] = "Manage availability or delete the item in your product menu.";
                return RedirectToAction("Index", "Owner");
            }

            _context.Latags.Remove(item);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [AllowAnonymous]
        public IActionResult BecomeSeller() => View();
    }
}
