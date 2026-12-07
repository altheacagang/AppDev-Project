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
    }
}