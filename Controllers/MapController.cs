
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

        [HttpGet]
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

            var pins = stalls.Select(s =>
            {
                var lat = s.Latitude ?? 14.5973m;
                var lng = s.Longitude ?? 121.0101m;

                var isLatag = s.IsStudentLatag;

                return new
                {
                    id = s.StallId,

                    stallNumber = s.StallNumber,

                    code = isLatag
                        ? "SL"
                        : $"{s.StallNumber:00}",

                    type = isLatag
                        ? "latag"
                        : "stall",

                    name = s.StallName,

                    x = isLatag
                        ? (int?)Math.Clamp(
                            Math.Round(
                                ((lng - 121.0090m) / 0.0040m) * 100m),
                            8m, 92m)
                        : null,

                    y = isLatag
                        ? (int?)Math.Clamp(
                            Math.Round(
                                ((lat - 14.5960m) / 0.0040m) * 100m),
                            15m, 88m)
                        : null
                };
            }).ToList();

            return Json(pins);
        }
    }
}
