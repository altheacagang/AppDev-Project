using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    public class LatagController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LatagController(ApplicationDbContext context)
        {
            _context = context;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;

            var activeLatags = await _context.Latags
                .Include(l => l.Stall)
                .Include(l => l.PostedBy)
                .Where(l => l.ExpiresAt == null || l.ExpiresAt > now)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();

            return View("Latag", activeLatags);
        }

        [AllowAnonymous]
        public async Task<IActionResult> Latag()
        {
            return await Index();
        }

        [Authorize]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new Latag
            {
                ExpiresAt = DateTime.UtcNow.AddHours(6)
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Latag model)
        {
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                ModelState.AddModelError(nameof(model.Title), "Title is required.");
            }

            if (model.ExpiresAt.HasValue)
            {
                var expiryUtc = model.ExpiresAt.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(model.ExpiresAt.Value, DateTimeKind.Local).ToUniversalTime()
                    : model.ExpiresAt.Value.ToUniversalTime();

                if (expiryUtc <= DateTime.UtcNow)
                {
                    ModelState.AddModelError(nameof(model.ExpiresAt), "Expiry time must be in the future.");
                }
                else
                {
                    model.ExpiresAt = expiryUtc;
                }
            }
            else
            {
                model.ExpiresAt = DateTime.UtcNow.AddHours(6);
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            ModelState.Remove("PostedById");
            ModelState.Remove("PostedBy");
            ModelState.Remove("Stall");
            ModelState.Remove("Product");
            ModelState.Remove("StallId");

            if (!ModelState.IsValid)
            {
                return View("Dashboard", model);
            }

            // Gumamit ng existing stall kung meron; kung wala, tingnan kung nullable na ang StallId
            var defaultStallId = await _context.Stalls
                .OrderBy(s => s.StallId)
                .Select(s => (int?)s.StallId)
                .FirstOrDefaultAsync();

            if (defaultStallId.HasValue)
            {
                model.StallId = defaultStallId.Value;
            }

            model.PostedById = userId;
            model.CreatedAt = DateTime.UtcNow;

            _context.Latags.Add(model);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var latag = await _context.Latags.FindAsync(id);
            if (latag == null)
            {
                return NotFound();
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (latag.PostedById != userId && !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            _context.Latags.Remove(latag);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [Authorize]
        public async Task<IActionResult> Dashboard()
        {
            var now = DateTime.UtcNow;

            var activeLatags = await _context.Latags
                .Include(l => l.Stall)
                .Include(l => l.PostedBy)
                .Where(l => l.ExpiresAt == null || l.ExpiresAt > now)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();

            return View(activeLatags);
        }
        public IActionResult BecomeSeller() => View();
    }
}