using LaGilap.Data;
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
                .Include(s => s.Products)
                .Include(s => s.Latags)
                .Where(s => s.IsActive)
                .OrderBy(s => s.StallId)
                .ToListAsync();

            return View("LagoonMap", stalls);
        }

        [HttpGet]
        public async Task<IActionResult> LivePins()
        {
            var stalls = await _context.Stalls
                .Include(s => s.Latags)
                .Where(s => s.IsActive)
                .OrderBy(s => s.StallId)
                .ToListAsync();

            var pins = stalls.Select(s =>
            {
                var lat = s.Latitude ?? 14.5973m;
                var lng = s.Longitude ?? 121.0101m;

                var isLatag = (s.Latags != null && s.Latags.Any()) ||
                              (!string.IsNullOrWhiteSpace(s.Landmark) && s.Landmark.Contains("Latag", StringComparison.OrdinalIgnoreCase));

                return new
                {
                    id = s.StallId,
                    code = isLatag ? "SL" : $"{s.StallId:00}",
                    type = isLatag ? "latag" : "stall",
                    name = s.StallName,
                    x = (int)Math.Clamp(Math.Round(((lng - 121.0090m) / 0.0040m) * 100m), 8m, 92m),
                    y = (int)Math.Clamp(Math.Round(((lat - 14.5960m) / 0.0040m) * 100m), 15m, 88m)
                };
            }).ToList();

            return Json(pins);
        }
    }
}