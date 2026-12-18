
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

        // Food stall directory
        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(s =>
                    s.StallName.Contains(search));
            }

            ViewData["Search"] = search;

            var stalls = await query
                .OrderBy(s => s.StallId)
                .ToListAsync();

            return View(stalls);
        }

        // Stall details and menu
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return RedirectToAction(nameof(Index));

            var stall = await _context.Stalls
                .AsNoTracking()
                .Include(s => s.Products)
                    .ThenInclude(p => p.Category)
                .Include(s => s.Reviews)
                .FirstOrDefaultAsync(s =>
                    s.StallId == id.Value &&
                    s.IsActive);

            if (stall == null)
                return RedirectToAction(nameof(Index));

            bool canOrder = false;

            string verificationStatus = "Guest";

            if (User.Identity?.IsAuthenticated == true)
            {
                verificationStatus = "Not Eligible";

                if (User.IsInRole("Student"))
                {
                    var userId = User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                    var latestRequest =
                        await _context.StudentVerifications
                            .AsNoTracking()
                            .Where(v => v.UserId == userId)
                            .OrderByDescending(v => v.SubmittedAt)
                            .ThenByDescending(v => v.VerificationId)
                            .FirstOrDefaultAsync();

                    verificationStatus =
                        latestRequest?.Status.ToString()
                        ?? "Not Submitted";

                    canOrder =
                        latestRequest?.Status ==
                        VerificationStatus.Approved;
                }
            }

            ViewBag.CanOrder = canOrder;
            ViewBag.VerificationStatus = verificationStatus;

            return View(stall);
        }
    }
}
