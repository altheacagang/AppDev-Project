using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        public AdminController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        public class AdminUserRow
        {
            public string Id { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public bool IsSuspended { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
        }

        public class AdminDashboardViewModel
        {
            public int PendingCount { get; set; }
            public int ApprovedCount { get; set; }
            public int RejectedCount { get; set; }
            public int TotalUsersCount { get; set; }
            public List<StudentVerification> Verifications { get; set; } = new();
            public List<AdminUserRow> Users { get; set; } = new();
        }

        private async Task<AdminDashboardViewModel> BuildDashboardViewModelAsync(string statusFilter)
        {
            var query = _context.StudentVerifications
                .Include(v => v.User)
                .Include(v => v.ReviewedBy)
                .OrderByDescending(v => v.SubmittedAt)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(statusFilter) &&
                statusFilter != "All" &&
                Enum.TryParse<VerificationStatus>(statusFilter, out var parsedStatus))
            {
                query = query.Where(v => v.Status == parsedStatus);
            }

            var allVerifications = await _context.StudentVerifications.ToListAsync();
            var filteredVerifications = await query.ToListAsync();

            var allUsers = await _userManager.Users
                .OrderBy(u => u.Email)
                .ToListAsync();

            var userRows = new List<AdminUserRow>();
            foreach (var u in allUsers)
            {
                var roles = await _userManager.GetRolesAsync(u);
                var isLocked = await _userManager.IsLockedOutAsync(u);

                userRows.Add(new AdminUserRow
                {
                    Id = u.Id,
                    Email = u.Email ?? u.UserName ?? string.Empty,
                    FullName = u.FullName,
                    Role = roles.FirstOrDefault() ?? "None",
                    IsSuspended = isLocked,
                    LockoutEnd = u.LockoutEnd
                });
            }

            return new AdminDashboardViewModel
            {
                PendingCount = allVerifications.Count(v => v.Status == VerificationStatus.Pending),
                ApprovedCount = allVerifications.Count(v => v.Status == VerificationStatus.Approved),
                RejectedCount = allVerifications.Count(v => v.Status == VerificationStatus.Rejected),
                TotalUsersCount = allUsers.Count,
                Verifications = filteredVerifications,
                Users = userRows
            };
        }

        [HttpGet]
        public async Task<IActionResult> Index(string statusFilter = "All")
        {
            var vm = await BuildDashboardViewModelAsync(statusFilter);
            ViewBag.StatusFilter = statusFilter;
            return View("Index", vm);
        }

        [HttpGet]
        public async Task<IActionResult> StudentVerifications(string statusFilter = "All")
        {
            var vm = await BuildDashboardViewModelAsync(statusFilter);
            ViewBag.StatusFilter = statusFilter;
            return View("StudentVerification", vm);
        }

        [HttpGet]
        public async Task<IActionResult> ViewIdImage(int id)
        {
            var verification = await _context.StudentVerifications.FindAsync(id);
            if (verification == null || string.IsNullOrWhiteSpace(verification.IdImagePath))
                return NotFound();

            var safeFileName = Path.GetFileName(verification.IdImagePath);
            var fullPath = Path.Combine(_environment.ContentRootPath, "App_Data", "StudentIds", safeFileName);

            if (!System.IO.File.Exists(fullPath))
                return NotFound();

            var ext = Path.GetExtension(safeFileName).ToLowerInvariant();
            var contentType = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".pdf" => "application/pdf",
                _ => "image/jpeg"
            };

            return PhysicalFile(fullPath, contentType);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var verification = await _context.StudentVerifications.FindAsync(id);
            if (verification == null)
            {
                TempData["ErrorMessage"] = "Hindi nahanap ang verification request.";
                return RedirectToAction(nameof(StudentVerifications));
            }

            var admin = await _userManager.GetUserAsync(User);
            verification.Status = VerificationStatus.Approved;
            verification.RejectionReason = null;
            verification.ReviewedById = admin?.Id;
            verification.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Na-approve na ang Student ID ({verification.StudentIdNumber}).";
            return RedirectToAction(nameof(StudentVerifications));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? rejectionReason)
        {
            var verification = await _context.StudentVerifications.FindAsync(id);
            if (verification == null)
            {
                TempData["ErrorMessage"] = "Hindi nahanap ang verification request.";
                return RedirectToAction(nameof(StudentVerifications));
            }

            var admin = await _userManager.GetUserAsync(User);
            verification.Status = VerificationStatus.Rejected;
            verification.RejectionReason = string.IsNullOrWhiteSpace(rejectionReason)
                ? "Hindi malinaw o hindi tugma ang isinumiteng Student ID."
                : rejectionReason.Trim();
            verification.ReviewedById = admin?.Id;
            verification.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Na-reject ang Student ID ({verification.StudentIdNumber}).";
            return RedirectToAction(nameof(StudentVerifications));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SuspendUser(string userId, int days = 30)
        {
            var currentAdmin = await _userManager.GetUserAsync(User);
            if (currentAdmin != null && currentAdmin.Id == userId)
            {
                TempData["ErrorMessage"] = "Hindi mo pwedeng i-suspend ang sarili mong admin account.";
                return RedirectToAction(nameof(StudentVerifications));
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                TempData["ErrorMessage"] = "Hindi nahanap ang user account.";
                return RedirectToAction(nameof(StudentVerifications));
            }

            await _userManager.SetLockoutEnabledAsync(user, true);
            var lockoutEnd = days > 0
                ? DateTimeOffset.UtcNow.AddDays(days)
                : DateTimeOffset.UtcNow.AddYears(100);

            await _userManager.SetLockoutEndDateAsync(user, lockoutEnd);
            TempData["SuccessMessage"] = $"Na-suspend ang account ni {user.Email}.";
            return RedirectToAction(nameof(StudentVerifications));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateUser(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                TempData["ErrorMessage"] = "Hindi nahanap ang user account.";
                return RedirectToAction(nameof(StudentVerifications));
            }

            await _userManager.SetLockoutEndDateAsync(user, null);
            TempData["SuccessMessage"] = $"Na-activate muli ang account ni {user.Email}.";
            return RedirectToAction(nameof(StudentVerifications));
        }
    }
}