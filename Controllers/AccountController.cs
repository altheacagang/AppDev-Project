using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext context,
            IWebHostEnvironment environment)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _environment = environment;
        }

        // ---------- Register ----------
        [HttpGet]
        public async Task<IActionResult> Register() => await RegistrationViewAsync();

        private async Task<IActionResult> RegistrationViewAsync()
        {
            ViewBag.OccupiedStallNumbers = await _context.Stalls
                .AsNoTracking().Where(s => s.StallNumber.HasValue)
                .Select(s => s.StallNumber!.Value).ToListAsync();
            return View("Register");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(
            string SelectedRole,
            string FullName,
            string Email,
            string Password,
            string ConfirmPassword,
            string? ContactNumber,
            string? StudentNumber,
            string? StallName,
            IFormFile? ProofFile,
            int? StallNumber)
        {
            if (string.IsNullOrWhiteSpace(Email) ||
                string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Email and password are required.");

                return await RegistrationViewAsync();
            }

            bool isStudentLatag = SelectedRole == "Latag";
            bool requiresProof =
                SelectedRole == "Student" || isStudentLatag;

            if (isStudentLatag)
            {
                SelectedRole = "Owner";
            }

            if (SelectedRole != "Student" &&
                SelectedRole != "Owner")
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Please choose Student, Stall Owner, or Student Seller.");

                return await RegistrationViewAsync();
            }

            if (SelectedRole == "Owner" && !isStudentLatag)
            {
                if (!StallNumber.HasValue || StallNumber.Value < 1 || StallNumber.Value > 27 || !ModelState.IsValid)
                {
                    ModelState.AddModelError(string.Empty, "Select a valid stall number from 01 to 27.");
                    return await RegistrationViewAsync();
                }
                if (await _context.Stalls.AnyAsync(s => s.StallNumber == StallNumber))
                {
                    ModelState.AddModelError(string.Empty, "That stall number is already occupied.");
                    return await RegistrationViewAsync();
                }
            }
            else
            {
                StallNumber = null;
            }

            if (Password != ConfirmPassword)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Passwords do not match.");

                return await RegistrationViewAsync();
            }

            if (requiresProof)
            {
                if (ProofFile == null || ProofFile.Length == 0)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Please upload your PUP Student ID or COR.");

                    return await RegistrationViewAsync();
                }

                var allowedExtensions = new[]
                {
                    ".jpg", ".jpeg", ".png", ".pdf"
                };

                var ext = Path.GetExtension(
                    ProofFile.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(ext))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Proof of identity must be a JPG, PNG, or PDF file.");

                    return await RegistrationViewAsync();
                }

                const long maxBytes = 5 * 1024 * 1024;

                if (ProofFile.Length > maxBytes)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Proof of identity must be 5 MB or smaller.");

                    return await RegistrationViewAsync();
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            var user = new ApplicationUser
            {
                UserName = Email,
                Email = Email,
                FullName = FullName ?? string.Empty,
                ContactNumber = ContactNumber,
                EmailConfirmed = true
            };

            var createResult =
                await _userManager.CreateAsync(user, Password);

            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                foreach (var error in createResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return await RegistrationViewAsync();
            }

            var roleResult = await _userManager.AddToRoleAsync(user, SelectedRole);
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                foreach (var error in roleResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return await RegistrationViewAsync();
            }

            if (requiresProof &&
                ProofFile != null &&
                ProofFile.Length > 0)
            {
                var ext = Path.GetExtension(
                    ProofFile.FileName).ToLowerInvariant();

                var contentType = ext switch
                {
                    ".png" => "image/png",
                    ".pdf" => "application/pdf",
                    _ => "image/jpeg"
                };

                // Save proof file in the shared database
                using var stream = new MemoryStream();

                await ProofFile.CopyToAsync(stream);

                var verification = new StudentVerification
                {
                    UserId = user.Id,

                    StudentIdNumber =
                        string.IsNullOrWhiteSpace(StudentNumber)
                        ? "PENDING-ID"
                        : StudentNumber.Trim(),

                    IdImagePath = $"{Guid.NewGuid():N}{ext}",

                    IdImage = new StudentIdImage
                    {
                        Data = stream.ToArray(),
                        ContentType = contentType
                    },

                    Status = VerificationStatus.Pending,
                    SubmittedAt = DateTime.UtcNow
                };

                _context.StudentVerifications.Add(verification);

                await _context.SaveChangesAsync();

                TempData["VerificationNotice"] =
                    $"Uploaded \"{ProofFile.FileName}\" for Admin verification.";
            }

            if (SelectedRole == "Owner")
            {
                var stall = new Stall
                {
                    OwnerId = user.Id,
                    StallNumber = StallNumber,
                    IsStudentLatag = isStudentLatag,

                    StallName =
                        !string.IsNullOrWhiteSpace(StallName)
                        ? StallName.Trim()
                        : (isStudentLatag
                            ? $"{(string.IsNullOrWhiteSpace(FullName)
                                ? "Student"
                                : FullName.Trim())}'s Latag"
                            : "Lagoon Food Stall"),

                    Description = isStudentLatag
                        ? "Daily student food offerings at the PUP Lagoon."
                        : "Fresh Lagoon meals and drinks for PUPians.",

                    Landmark = isStudentLatag
                        ? "Latag Spot · Lagoon"
                        : $"Stall #{StallNumber:00} · Lagoon",

                    OpenTime = new TimeSpan(8, 0, 0),
                    CloseTime = new TimeSpan(18, 0, 0),
                    Latitude = 14.5973m,
                    Longitude = 121.0101m,
                    IsActive = true
                };

                _context.Stalls.Add(stall);

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    ModelState.AddModelError(string.Empty,
                        "Unable to reserve the stall. It may already be occupied. Please try again.");
                    return await RegistrationViewAsync();
                }
            }

            await transaction.CommitAsync();

            await _signInManager.SignInAsync(
                user, isPersistent: false);

            if (SelectedRole == "Owner" && !isStudentLatag)
            {
                return RedirectToAction("Index", "Owner");
            }

            return RedirectToAction(
                "Verification", "Account");
        }

        // ---------- Login ----------
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string Email,
            string Password,
            string? AdminKeyCode,
            bool RememberMe = false,
            string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (string.IsNullOrWhiteSpace(Email) ||
                string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View();
            }

            var result =
                await _signInManager.PasswordSignInAsync(
                    Email,
                    Password,
                    isPersistent: RememberMe,
                    lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View();
            }

            var user =
                await _userManager.FindByEmailAsync(Email);

            if (user == null)
            {
                await _signInManager.SignOutAsync();

                return RedirectToAction(nameof(Login));
            }

            // Admin account
            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                return RedirectToAction(
                    "StudentVerifications", "Admin");
            }

            // Get latest verification request
            var latestRequest =
                await _context.StudentVerifications
                    .AsNoTracking()
                    .Where(v => v.UserId == user.Id)
                    .OrderByDescending(v => v.SubmittedAt)
                    .ThenByDescending(v => v.VerificationId)
                    .FirstOrDefaultAsync();

            // Student account
            if (await _userManager.IsInRoleAsync(user, "Student"))
            {
                if (latestRequest == null ||
                    latestRequest.Status != VerificationStatus.Approved)
                {
                    return RedirectToAction(
                        "Verification", "Account");
                }
            }

            // Owner or Student Seller
            if (await _userManager.IsInRoleAsync(user, "Owner"))
            {
                if (latestRequest != null &&
                    latestRequest.Status != VerificationStatus.Approved)
                {
                    return RedirectToAction(
                        "Verification", "Account");
                }

                return RedirectToAction("Index", "Owner");
            }

            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        // ---------- Student Verification ----------
        [Authorize(Roles = "Student,Owner")]
        [HttpGet]
        public async Task<IActionResult> Verification()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            var latestRequest =
                await _context.StudentVerifications
                    .AsNoTracking()
                    .Where(v => v.UserId == user.Id)
                    .OrderByDescending(v => v.SubmittedAt)
                    .ThenByDescending(v => v.VerificationId)
                    .FirstOrDefaultAsync();

            ViewBag.FullName = user.FullName;
            ViewBag.UserEmail = user.Email;
            ViewBag.UserName = user.UserName;
            ViewBag.LatestRequest = latestRequest;

            ViewBag.IsSeller =
                await _userManager.IsInRoleAsync(user, "Owner");

            return View();
        }

        // ---------- Logout ----------
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();

            return RedirectToAction("Index", "Home");
        }

        // ---------- Access Denied ----------
        public IActionResult AccessDenied() => View();
    }
}
