
using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [AllowAnonymous]
    public class StallsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StallsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Display uploaded stall picture
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Picture(int id)
        {
            var image = await _context.StallImages
                .AsNoTracking()
                .FirstOrDefaultAsync(i =>
                    i.StallId == id &&
                    i.Stall != null &&
                    i.Stall.IsActive);

            if (image == null)
                return NotFound();

            if (image.ContentType != "image/jpeg" &&
                image.ContentType != "image/png" &&
                image.ContentType != "image/webp")
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(image.Data, image.ContentType);
        }

        // Food stall directory
        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(s =>
                    s.StallName.Contains(search));
            }

            ViewData["Search"] = search;

            // Sort using actual assigned stall numbers
            var stalls = await query
                .OrderBy(s => s.IsStudentLatag)
                .ThenBy(s => s.StallNumber ?? int.MaxValue)
                .ThenBy(s => s.StallId)
                .ToListAsync();

            // Identify stalls with uploaded pictures
            ViewBag.StallImageIds = await _context.StallImages
                .AsNoTracking()
                .Select(i => i.StallId)
                .ToListAsync();

            return View(stalls);
        }

        // Mask the reviewer's name
        private static string MaskName(string name)
        {
            return string.Join(" ",
                name.Trim()
                    .ToUpperInvariant()
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(word => word.Length <= 2
                        ? new string('*', word.Length)
                        : word[0] +
                          new string('*', word.Length - 2) +
                          word[^1]));
        }

        // Stall details and menu
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return RedirectToAction(nameof(Index));

            var stall = await _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Include(s => s.Reviews)
                .FirstOrDefaultAsync(s =>
                    s.StallId == id.Value &&
                    s.IsActive);

            if (stall == null)
                return RedirectToAction(nameof(Index));

            // Check if the stall has an uploaded picture
            ViewBag.HasStallImage = await _context.StallImages
                .AsNoTracking()
                .AnyAsync(i => i.StallId == stall.StallId);

            bool canOrder = false;

            string verificationStatus = "Guest";

            if (User.Identity?.IsAuthenticated == true)
            {
                verificationStatus = "Not Eligible";

                if (User.IsInRole("Student"))
                {
                    var userId = User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                    var latestRequest =
                        await _context.StudentVerifications
                            .AsNoTracking()
                            .Where(v => v.UserId == userId)
                            .OrderByDescending(v => v.SubmittedAt)
                            .ThenByDescending(v => v.VerificationId)
                            .FirstOrDefaultAsync();

                    verificationStatus =
                        latestRequest?.Status.ToString()
                        ?? "Not Submitted";

                    canOrder =
                        latestRequest?.Status ==
                        VerificationStatus.Approved;
                }
            }

            // FR-012 and FR-013: Reviews and Ratings

            var reviewNames = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.StallId == stall.StallId)
                .Select(r => new
                {
                    r.ReviewId,
                    r.IsAnonymous,
                    FullName = r.Student != null
                        ? r.Student.FullName
                        : "Student"
                })
                .ToListAsync();

            var reviewerNames = reviewNames.ToDictionary(
                r => r.ReviewId,
                r =>
                {
                    var name = string.IsNullOrWhiteSpace(r.FullName)
                        ? "Student"
                        : r.FullName.Trim();

                    return r.IsAnonymous
                        ? MaskName(name)
                        : name.ToUpperInvariant();
                });

            // Calculate average rating
            var averageRating = stall.Reviews.Any()
                ? stall.Reviews.Average(r => r.Rating)
                : 0.0;

            // Count all reviews
            var totalReviews = stall.Reviews.Count();

            // Count ratings from 1 to 5 stars
            var ratingBreakdown = Enumerable.Range(1, 5)
                .ToDictionary(
                    rating => rating,
                    rating => stall.Reviews.Count(
                        r => r.Rating == rating));

            ViewBag.ReviewerNames = reviewerNames;
            ViewBag.AverageRating = averageRating;
            ViewBag.TotalReviews = totalReviews;
            ViewBag.RatingBreakdown = ratingBreakdown;

            ViewBag.CanOrder = canOrder;
            ViewBag.VerificationStatus = verificationStatus;

            return View(stall);
        }
    }
}
