using LaGilap.Data;
using LaGilap.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    public class MapController : Controller
    {
        private readonly ApplicationDbContext _context;

        public MapController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var stalls = await _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                .Include(s => s.Latags)
                .Where(s => s.IsActive &&
                    (s.StallNumber.HasValue || s.IsStudentLatag))
                .OrderBy(s => s.IsStudentLatag)
                .ThenBy(s => s.StallNumber)
                .ThenBy(s => s.StallId)
                .ToListAsync();

            return View("LagoonMap", stalls);
        }

        // Current pins, used by the seller map to stay updated
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LivePins()
        {
            var stalls = await _context.Stalls
                .AsNoTracking()
                .Where(s => s.IsActive &&
                    (s.StallNumber.HasValue || s.IsStudentLatag))
                .OrderBy(s => s.IsStudentLatag)
                .ThenBy(s => s.StallNumber)
                .ThenBy(s => s.StallId)
                .ToListAsync();

            // Sellers who have not pinned a location yet are left out
            var pins = stalls
                .Where(s => !s.IsStudentLatag || LagoonPins.IsPinned(s))
                .Select(s => new
                {
                    id = s.StallId,
                    stallNumber = s.StallNumber,
                    code = s.IsStudentLatag ? "SL" : $"{s.StallNumber:00}",
                    type = s.IsStudentLatag ? "latag" : "stall",
                    name = s.StallName,
                    x = s.IsStudentLatag ? (int?)LagoonPins.X(s) : null,
                    y = s.IsStudentLatag ? (int?)LagoonPins.Y(s) : null
                })
                .ToList();

            return Json(pins);
        }
    }
}