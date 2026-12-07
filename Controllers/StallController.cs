using LaGilap.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    public class StallsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StallsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var stalls = await _context.Stalls
                .Include(s => s.Products)
                .Where(s => s.IsActive)
                .OrderBy(s => s.StallId)
                .ToListAsync();

            return View(stalls);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return RedirectToAction(nameof(Index));
            }

            var stall = await _context.Stalls
                .Include(s => s.Products)
                .FirstOrDefaultAsync(s => s.StallId == id.Value);

            if (stall == null)
            {
                return RedirectToAction(nameof(Index));
            }

            return View(stall);
        }
    }
}