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

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Picture(int id)
        {
            var image = await _context.StallImages.AsNoTracking()
                .FirstOrDefaultAsync(i => i.StallId == id && i.Stall != null &&
                    i.Stall.IsActive && (i.Stall.StallNumber.HasValue || i.Stall.IsStudentLatag));
            if (image == null) return NotFound();
            if (image.ContentType != "image/jpeg" && image.ContentType != "image/png" &&
                image.ContentType != "image/webp") return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image.Data, image.ContentType);
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> ProductPicture(int id)
        {
            var image = await _context.ProductImages.AsNoTracking()
                .Include(i => i.Product).ThenInclude(p => p!.Stall)
                .FirstOrDefaultAsync(i => i.ProductId == id);
            var stall = image?.Product?.Stall;
            if (image == null || stall == null) return NotFound();

            var isOwner = User.IsInRole("Owner") &&
                stall.OwnerId == User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!isOwner)
            {
                if (!stall.IsActive || (!stall.StallNumber.HasValue && !stall.IsStudentLatag))
                    return NotFound();
                if (stall.IsStudentLatag)
                {
                    var latest = await _context.StudentVerifications.AsNoTracking()
                        .Where(v => v.UserId == stall.OwnerId)
                        .OrderByDescending(v => v.SubmittedAt)
                        .ThenByDescending(v => v.VerificationId)
                        .FirstOrDefaultAsync();
                    if (latest?.Status != VerificationStatus.Approved) return NotFound();
                }
            }
            if (image.ContentType != "image/jpeg" && image.ContentType != "image/png" &&
                image.ContentType != "image/webp") return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image.Data, image.ContentType);
        }

        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Stalls.AsNoTracking()
                .Include(s => s.Products).ThenInclude(p => p.Category)
                .Where(s => s.IsActive && s.StallNumber.HasValue && !s.IsStudentLatag);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchText = search.Trim();
                if (int.TryParse(searchText.TrimStart('#'), out int stallNumber))
                    query = query.Where(s => s.StallName.Contains(searchText) || s.StallNumber == stallNumber);
                else
                    query = query.Where(s => s.StallName.Contains(searchText));
            }
            ViewData["Search"] = search;
            var stalls = await query.OrderBy(s => s.StallNumber).ThenBy(s => s.StallId).ToListAsync();
            ViewBag.StallImageIds = await _context.StallImages.AsNoTracking().Select(i => i.StallId).ToListAsync();
            return View(stalls);
        }

        private static string MaskName(string name)
        {
            return string.Join(" ", name.Trim().ToUpperInvariant()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Length <= 2 ? new string('*', word.Length)
                    : word[0] + new string('*', word.Length - 2) + word[^1]));
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return RedirectToAction(nameof(Index));
            var stall = await _context.Stalls.AsNoTracking()
                .Include(s => s.Products).ThenInclude(p => p.Category)
                .Include(s => s.Reviews)
                .FirstOrDefaultAsync(s => s.StallId == id.Value && s.IsActive &&
                    (s.StallNumber.HasValue || s.IsStudentLatag));
            if (stall == null) return RedirectToAction(nameof(Index));

            // Both permanent stalls and Student Latag sellers use this details page.
            ViewBag.HasStallImage = await _context.StallImages.AsNoTracking()
                .AnyAsync(i => i.StallId == stall.StallId);
            ViewBag.ProductImageIds = await _context.ProductImages.AsNoTracking()
                .Where(i => i.Product != null && i.Product.StallId == stall.StallId)
                .Select(i => i.ProductId).ToListAsync();
            bool canOrder = false;
            string verificationStatus = "Guest";
            if (User.Identity?.IsAuthenticated == true)
            {
                verificationStatus = "Not Eligible";
                if (User.IsInRole("Student"))
                {
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    var latestRequest = await _context.StudentVerifications.AsNoTracking()
                        .Where(v => v.UserId == userId)
                        .OrderByDescending(v => v.SubmittedAt)
                        .ThenByDescending(v => v.VerificationId).FirstOrDefaultAsync();
                    verificationStatus = latestRequest?.Status.ToString() ?? "Not Submitted";
                    canOrder = latestRequest?.Status == VerificationStatus.Approved;
                }
            }
            var reviewNames = await _context.Reviews.AsNoTracking()
                .Where(r => r.StallId == stall.StallId)
                .Select(r => new { r.ReviewId, r.IsAnonymous,
                    FullName = r.Student != null ? r.Student.FullName : "Student" }).ToListAsync();
            ViewBag.ReviewerNames = reviewNames.ToDictionary(r => r.ReviewId, r =>
            {
                var name = string.IsNullOrWhiteSpace(r.FullName) ? "Student" : r.FullName.Trim();
                return r.IsAnonymous ? MaskName(name) : name.ToUpperInvariant();
            });
            ViewBag.AverageRating = stall.Reviews.Any() ? stall.Reviews.Average(r => r.Rating) : 0.0;
            ViewBag.TotalReviews = stall.Reviews.Count();
            ViewBag.RatingBreakdown = Enumerable.Range(1, 5)
                .ToDictionary(rating => rating, rating => stall.Reviews.Count(r => r.Rating == rating));
            ViewBag.CanOrder = canOrder;
            ViewBag.VerificationStatus = verificationStatus;
            return View(stall);
        }
    }
}
