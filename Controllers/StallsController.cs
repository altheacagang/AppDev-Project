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
        private readonly ApplicationDbContext _context;

        public StallsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Directory + optional search by stall name (FR-007, FR-009)
        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(s => s.StallName.Contains(search));

            ViewData["Search"] = search;

            var stalls = await query.OrderBy(s => s.StallId).ToListAsync();
            return View(stalls);
        }

        // Stall details: info, menu, prices, reviews (FR-008)
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return RedirectToAction(nameof(Index));

            var stall = await _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Include(s => s.Reviews)
                .FirstOrDefaultAsync(s => s.StallId == id.Value && s.IsActive);

            if (stall == null)
                return RedirectToAction(nameof(Index));

            return View(stall);
        }
    }
}