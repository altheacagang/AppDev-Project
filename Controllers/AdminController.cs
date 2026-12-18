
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

            // Student, Student Latag, Stall Owner, or Admin
            public string AccountType { get; set; } = string.Empty;
            public string? ContactNumber { get; set; }
            public string? StallNames { get; set; }
            public int OrderCount { get; set; }
            public bool IsSuspended { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
        }

        public class AdminDashboardViewModel
        {
            public int PendingCount { get; set; }
            public int ApprovedCount { get; set; }
            public int RejectedCount { get; set; }
            public int TotalUsersCount { get; set; }

            public int StudentCount => CountType("Student");
            public int LatagCount => CountType("Student Latag");
            public int OwnerCount => CountType("Stall Owner");

            private int CountType(string accountType) =>
                Users.Count(u => u.AccountType == accountType);

            // Account type of the user who sent a verification
            public string AccountTypeOf(string userId) =>
                Users.FirstOrDefault(u => u.Id == userId)
                    ?.AccountType ?? "Student";

            public List<StudentVerification> Verifications
                { get; set; } = new();

            public List<AdminUserRow> Users
                { get; set; } = new();
        }

        // ---------- Account Type ----------
        // Stall owners and student Latag sellers both use the Owner role.
        // Only student sellers submit a Student ID when they register.
        private static string GetAccountType(
            IList<string> roles, bool hasStudentId)
        {
            if (roles.Contains("Admin"))
                return "Admin";

            if (roles.Contains("Owner"))
                return hasStudentId ? "Student Latag" : "Stall Owner";

            return "Student";
        }

        // ---------- Dashboard ----------
        private async Task<AdminDashboardViewModel>
            BuildDashboardViewModelAsync(string statusFilter)
        {
            var allVerifications =
                await _context.StudentVerifications
                    .AsNoTracking()
                    .Include(v => v.User)
                    .Include(v => v.ReviewedBy)
                    .OrderByDescending(v => v.SubmittedAt)
                    .ThenByDescending(v => v.VerificationId)
                    .ToListAsync();

            // Get only the latest application per user
            var latestVerifications = allVerifications
                .GroupBy(v => v.UserId)
                .Select(g => g.First())
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .ToList();

            var filteredVerifications = latestVerifications;

            // Filter by verification status
            if (!string.IsNullOrWhiteSpace(statusFilter) &&
                statusFilter != "All" &&
                Enum.TryParse<VerificationStatus>(
                    statusFilter, true, out var parsedStatus))
            {
                filteredVerifications = latestVerifications
                    .Where(v => v.Status == parsedStatus)
                    .ToList();
            }

            var allUsers = await _userManager.Users
                .OrderBy(u => u.Email)
                .ToListAsync();

            var userRows = new List<AdminUserRow>();

            // Users who submitted a Student ID or COR
            var usersWithStudentId = latestVerifications
                .Select(v => v.UserId)
                .ToHashSet();

            // Stall names of each owner
            var stalls = await _context.Stalls
                .AsNoTracking()
                .OrderBy(s => s.StallName)
                .Select(s => new { s.OwnerId, s.StallName })
                .ToListAsync();

            // Checked-out orders (Pending means still in the cart)
            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.Status != OrderStatus.Pending)
                .Select(o => new
                {
                    o.StudentId,
                    OwnerId = o.Stall!.OwnerId
                })
                .ToListAsync();

            var stallNamesByOwner = stalls
                .GroupBy(s => s.OwnerId)
                .ToDictionary(
                    g => g.Key,
                    g => string.Join(", ",
                        g.Select(s => s.StallName)));

            foreach (var u in allUsers)
            {
                var roles =
                    await _userManager.GetRolesAsync(u);

                var isLocked =
                    await _userManager.IsLockedOutAsync(u);

                userRows.Add(new AdminUserRow
                {
                    Id = u.Id,
                    Email = u.Email ?? u.UserName ?? string.Empty,
                    FullName = u.FullName,
                    Role = roles.FirstOrDefault() ?? "None",
                    AccountType = GetAccountType(
                        roles, usersWithStudentId.Contains(u.Id)),
                    ContactNumber = u.ContactNumber,
                    StallNames =
                        stallNamesByOwner.GetValueOrDefault(u.Id),
                    OrderCount = orders.Count(o =>
                        o.StudentId == u.Id || o.OwnerId == u.Id),
                    IsSuspended = isLocked,
                    LockoutEnd = u.LockoutEnd
                });
            }

            return new AdminDashboardViewModel
            {
                PendingCount = latestVerifications.Count(v =>
                    v.Status == VerificationStatus.Pending),

                ApprovedCount = latestVerifications.Count(v =>
                    v.Status == VerificationStatus.Approved),

                RejectedCount = latestVerifications.Count(v =>
                    v.Status == VerificationStatus.Rejected),

                TotalUsersCount = allUsers.Count,

                Verifications = filteredVerifications,

                Users = userRows
            };
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string statusFilter = "All")
        {
            var vm =
                await BuildDashboardViewModelAsync(statusFilter);

            ViewBag.StatusFilter = statusFilter;

            return View("Index", vm);
        }

        [HttpGet]
        public async Task<IActionResult> StudentVerifications(
            string statusFilter = "All")
        {
            var vm =
                await BuildDashboardViewModelAsync(statusFilter);

            ViewBag.StatusFilter = statusFilter;

            return View("StudentVerification", vm);
        }

        // ---------- Reviews and Ratings ----------
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Reviews()
        {
            var reviews = await _context.Reviews
                .AsNoTracking()
                .Include(r => r.Student)
                .Include(r => r.Stall)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.ReviewId)
                .ToListAsync();

            ViewBag.TotalReviews = reviews.Count;

            ViewBag.AnonymousCount = reviews.Count(
                r => r.IsAnonymous);

            ViewBag.PublicCount = reviews.Count(
                r => !r.IsAnonymous);

            ViewBag.AverageRating = reviews.Any()
                ? reviews.Average(r => r.Rating)
                : 0.0;

            return View("Reviews", reviews);
    }

        // ---------- View Student ID or COR ----------
        [HttpGet]
        public async Task<IActionResult> ViewIdImage(int id)
        {
            // Retrieve the proof from the shared database
            var image = await _context.Set<StudentIdImage>()
                .AsNoTracking()
                .FirstOrDefaultAsync(i =>
                    i.VerificationId == id);

            if (image == null)
            {
                return NotFound();
            }

            var contentType = image.ContentType switch
            {
                "image/jpeg" => "image/jpeg",
                "image/png" => "image/png",
                "image/webp" => "image/webp",
                "application/pdf" => "application/pdf",
                _ => "application/octet-stream"
            };

            // Prevent caching of private student documents
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store";

            return File(image.Data, contentType);
        }

        // ---------- Check latest pending request ----------
        private async Task<StudentVerification?>
            GetReviewableRequestAsync(int id)
        {
            var verification =
                await _context.StudentVerifications
                    .FindAsync(id);

            if (verification == null)
            {
                TempData["ErrorMessage"] =
                    "Verification request not found.";

                return null;
            }

            var latestRequest =
                await _context.StudentVerifications
                    .AsNoTracking()
                    .Where(v =>
                        v.UserId == verification.UserId)
                    .OrderByDescending(v => v.SubmittedAt)
                    .ThenByDescending(v => v.VerificationId)
                    .FirstOrDefaultAsync();

            if (latestRequest == null ||
                latestRequest.VerificationId != id)
            {
                TempData["ErrorMessage"] =
                    "This is an outdated application. Please review the latest submission.";

                return null;
            }

            if (latestRequest.Status !=
                VerificationStatus.Pending)
            {
                TempData["ErrorMessage"] =
                    "This application has already been reviewed.";

                return null;
            }

            return verification;
        }

        // ---------- Approve ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var verification =
                await GetReviewableRequestAsync(id);

            if (verification == null)
            {
                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            var admin =
                await _userManager.GetUserAsync(User);

            if (admin == null)
                return Challenge();

            var updatedRows =
                await _context.StudentVerifications
                    .Where(v =>
                        v.VerificationId == id &&
                        v.Status == VerificationStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            v => v.Status,
                            VerificationStatus.Approved)
                        .SetProperty(
                            v => v.RejectionReason,
                            (string?)null)
                        .SetProperty(
                            v => v.ReviewedById,
                            admin.Id)
                        .SetProperty(
                            v => v.ReviewedAt,
                            DateTime.UtcNow));

            if (updatedRows == 0)
            {
                TempData["ErrorMessage"] =
                    "This application has already been reviewed.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            TempData["SuccessMessage"] =
                $"Student ID ({verification.StudentIdNumber}) has been approved.";

            return RedirectToAction(
                nameof(StudentVerifications));
        }

        // ---------- Reject ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(
            int id, string? rejectionReason)
        {
            var verification =
                await GetReviewableRequestAsync(id);

            if (verification == null)
            {
                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            var admin =
                await _userManager.GetUserAsync(User);

            if (admin == null)
                return Challenge();

            var reason =
                string.IsNullOrWhiteSpace(rejectionReason)
                    ? "The submitted Student ID or COR is unclear or invalid."
                    : rejectionReason.Trim();

            if (reason.Length > 300)
            {
                TempData["ErrorMessage"] =
                    "Rejection reason must not exceed 300 characters.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            var updatedRows =
                await _context.StudentVerifications
                    .Where(v =>
                        v.VerificationId == id &&
                        v.Status == VerificationStatus.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            v => v.Status,
                            VerificationStatus.Rejected)
                        .SetProperty(
                            v => v.RejectionReason,
                            reason)
                        .SetProperty(
                            v => v.ReviewedById,
                            admin.Id)
                        .SetProperty(
                            v => v.ReviewedAt,
                            DateTime.UtcNow));

            if (updatedRows == 0)
            {
                TempData["ErrorMessage"] =
                    "This application has already been reviewed.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            TempData["SuccessMessage"] =
                $"Student ID ({verification.StudentIdNumber}) has been rejected.";

            return RedirectToAction(
                nameof(StudentVerifications));
        }

        // ---------- Suspend User ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SuspendUser(
            string userId, int days = 30)
        {
            var currentAdmin =
                await _userManager.GetUserAsync(User);

            if (currentAdmin != null &&
                currentAdmin.Id == userId)
            {
                TempData["ErrorMessage"] =
                    "You cannot suspend your own admin account.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            var user =
                await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "User account not found.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            await _userManager.SetLockoutEnabledAsync(
                user, true);

            var lockoutEnd = days > 0
                ? DateTimeOffset.UtcNow.AddDays(days)
                : DateTimeOffset.UtcNow.AddYears(100);

            await _userManager.SetLockoutEndDateAsync(
                user, lockoutEnd);

            TempData["SuccessMessage"] =
                $"Account {user.Email} has been suspended.";

            return RedirectToAction(
                nameof(StudentVerifications));
        }

        // ---------- Delete User ----------
        // For test accounts. This also deletes the account's orders and
        // reviews, including orders placed by others at its stall.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            var user =
                await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "User account not found.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                TempData["ErrorMessage"] =
                    "Admin accounts cannot be deleted.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            var stallIds = await _context.Stalls
                .Where(s => s.OwnerId == userId)
                .Select(s => s.StallId)
                .ToListAsync();

            var hasOtherLatags = await _context.Latags.AnyAsync(l =>
                stallIds.Contains(l.StallId) &&
                l.PostedById != userId);

            if (hasOtherLatags)
            {
                TempData["ErrorMessage"] =
                    $"Other users have Latag posts linked to the stall of {user.Email}. Delete those posts first, or suspend the account instead.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            try
            {
                // If one step fails, nothing is deleted
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                // Reviews must be deleted before their orders
                await _context.Reviews
                    .Where(r =>
                        r.StudentId == userId ||
                        stallIds.Contains(r.StallId) ||
                        r.Order!.StudentId == userId ||
                        stallIds.Contains(r.Order!.StallId))
                    .ExecuteDeleteAsync();

                // Carts and orders (their items are deleted with them)
                await _context.Orders
                    .Where(o =>
                        o.StudentId == userId ||
                        stallIds.Contains(o.StallId))
                    .ExecuteDeleteAsync();

                await _context.Latags
                    .Where(l => l.PostedById == userId)
                    .ExecuteDeleteAsync();

                // Menu items and stalls
                await _context.Products
                    .Where(p => stallIds.Contains(p.StallId))
                    .ExecuteDeleteAsync();

                await _context.Stalls
                    .Where(s => s.OwnerId == userId)
                    .ExecuteDeleteAsync();

                // Student ID images and verification requests
                await _context.Set<StudentIdImage>()
                    .Where(i => i.Verification!.UserId == userId)
                    .ExecuteDeleteAsync();

                await _context.StudentVerifications
                    .Where(v => v.UserId == userId)
                    .ExecuteDeleteAsync();

                var result = await _userManager.DeleteAsync(user);

                if (!result.Succeeded)
                {
                    TempData["ErrorMessage"] =
                        "The account could not be deleted. Please try again.";

                    return RedirectToAction(
                        nameof(StudentVerifications));
                }

                await transaction.CommitAsync();
            }
            catch (Exception ex) when (
                ex is DbUpdateException ||
                ex is System.Data.Common.DbException)
            {
                TempData["ErrorMessage"] =
                    "The account still has linked records and was not deleted. Suspend it instead.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            TempData["SuccessMessage"] =
                $"Account {user.Email} has been deleted.";

            return RedirectToAction(
                nameof(StudentVerifications));
        }

        // ---------- Activate User ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateUser(
            string userId)
        {
            var user =
                await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["ErrorMessage"] =
                    "User account not found.";

                return RedirectToAction(
                    nameof(StudentVerifications));
            }

            await _userManager.SetLockoutEndDateAsync(
                user, null);

            TempData["SuccessMessage"] =
                $"Account {user.Email} has been activated.";

            return RedirectToAction(
                nameof(StudentVerifications));
        }
    }
}
