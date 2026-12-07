using LaGilap.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    // Public pages: guests can browse without logging in (FR-014)
    [AllowAnonymous]
    public class StallsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public StallsController(ApplicationDbContext db) => _db = db;

        // Directory + search (FR-007, FR-009)
        public async Task<IActionResult> Index(string? search)
        {
            var query = _db.Stalls
                .AsNoTracking()
                .Include(s => s.Products.Where(p => p.IsAvailable))
                    .ThenInclude(p => p.Category)
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(s => s.StallName.Contains(search));

            ViewData["Search"] = search;
            ViewData["Categories"] = await _db.Categories
                .AsNoTracking().OrderBy(c => c.CategoryName).ToListAsync();
            ViewData["Now"] = ManilaNow().TimeOfDay;

            return View(await query.OrderBy(s => s.StallName).ToListAsync());
        }

        // Stall details: info, menu, prices, reviews (FR-008)
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var stall = await _db.Stalls
                .AsNoTracking()
                .Include(s => s.Products.Where(p => p.IsAvailable))
                    .ThenInclude(p => p.Category)
                .Include(s => s.Reviews)
                .FirstOrDefaultAsync(s => s.StallId == id && s.IsActive);

            if (stall == null) return NotFound();
            return View(stall);
        }

        // "Open Now" should use Philippine time, whatever the server's clock says
        private static DateTime ManilaNow()
        {
            try
            {
                return TimeZoneInfo.ConvertTime(DateTime.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"));
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return DateTime.Now;
            }
        }
    }
}