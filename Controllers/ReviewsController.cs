
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Student")]
    public class ReviewsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReviewsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Check student verification
        private async Task<bool> IsVerifiedAsync(string userId)
        {
            var verification = await _context.StudentVerifications
                .Where(v => v.UserId == userId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();

            return verification?.Status == VerificationStatus.Approved;
        }

        // Display the review form
        [HttpGet]
        public async Task<IActionResult> Create(int orderId)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return Challenge();

            if (!await IsVerifiedAsync(userId))
                return Forbid();

            var order = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Review)
                .FirstOrDefaultAsync(o =>
                    o.OrderId == orderId &&
                    o.StudentId == userId);

            if (order == null)
                return NotFound();

            if (order.Status != OrderStatus.Completed)
                return BadRequest("Only completed orders can be reviewed.");

            if (order.Review != null)
                return BadRequest("You already reviewed this order.");

            var student = await _userManager.GetUserAsync(User);

            ViewBag.StallName = order.Stall?.StallName;
            ViewBag.StudentName = student?.FullName ?? "Student";

            var review = new Review
            {
                OrderId = order.OrderId,
                StallId = order.StallId,
                StudentId = userId,
                IsAnonymous = false
            };

            return View(review);
        }

        // Submit and save the review
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            int orderId,
            int rating,
            string? comment,
            bool isAnonymous)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return Challenge();

            if (!await IsVerifiedAsync(userId))
                return Forbid();

            var order = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.Review)
                .FirstOrDefaultAsync(o =>
                    o.OrderId == orderId &&
                    o.StudentId == userId);

            if (order == null)
                return NotFound();

            if (order.Status != OrderStatus.Completed)
                return BadRequest("Only completed orders can be reviewed.");

            if (order.Review != null)
                return BadRequest("You already reviewed this order.");

            var review = new Review
            {
                StudentId = userId,
                StallId = order.StallId,
                OrderId = order.OrderId,
                Rating = rating,
                Comment = comment?.Trim(),
                IsAnonymous = isAnonymous,
                CreatedAt = DateTime.UtcNow
            };

            var student = await _userManager.GetUserAsync(User);

            ViewBag.StallName = order.Stall?.StallName;
            ViewBag.StudentName = student?.FullName ?? "Student";

            if (rating < 1 || rating > 5)
            {
                ModelState.AddModelError(
                    "Rating", "Please select a rating from 1 to 5.");
            }

            if (comment != null && comment.Length > 500)
            {
                ModelState.AddModelError(
                    "Comment", "Review must not exceed 500 characters.");
            }

            if (!ModelState.IsValid)
                return View(review);

            _context.Reviews.Add(review);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _context.Entry(review).State = EntityState.Detached;

                if (await _context.Reviews.AnyAsync(
                    r => r.OrderId == orderId))
                {
                    return BadRequest("You already reviewed this order.");
                }

                ModelState.AddModelError(
                    "", "Unable to save your review. Please try again.");

                return View(review);
            }

            TempData["Success"] = "Review submitted successfully!";

            return RedirectToAction(
                "Details",
                "Stalls",
                new { id = order.StallId });
        }
    }
}
