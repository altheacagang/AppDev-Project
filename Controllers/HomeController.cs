using LaGilap.Models;
using LaGilap.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace LaGilap.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var stalls = await _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                .Where(s => s.IsActive &&
                    s.StallNumber.HasValue &&
                    !s.IsStudentLatag)
                .OrderBy(s => s.StallNumber)
                .Take(3)
                .ToListAsync();

            ViewBag.StallImageIds = await _context.StallImages
                .AsNoTracking()
                .Select(i => i.StallId)
                .ToListAsync();

            return View(stalls);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id
                    ?? HttpContext.TraceIdentifier
            });
        }
    }
}