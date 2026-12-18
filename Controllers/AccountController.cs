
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
        public IActionResult Register() => View();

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
            IFormFile? ProofFile)
        {
            if (string.IsNullOrWhiteSpace(Email) ||
                string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Email and password are required.");

                return View();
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

                return View();
            }

            if (Password != ConfirmPassword)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Passwords do not match.");

                return View();
            }

            if (requiresProof)
            {
                if (ProofFile == null || ProofFile.Length == 0)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Please upload your PUP Student ID or COR.");

                    return View();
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

                    return View();
                }

                const long maxBytes = 5 * 1024 * 1024;

                if (ProofFile.Length > maxBytes)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Proof of identity must be 5 MB or smaller.");

                    return View();
                }
            }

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
                foreach (var error in createResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return View();
            }

            await _userManager.AddToRoleAsync(
                user, SelectedRole);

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
                        : "East Walkway",

                    OpenTime = new TimeSpan(8, 0, 0),
                    CloseTime = new TimeSpan(18, 0, 0),
                    Latitude = 14.5973m,
                    Longitude = 121.0101m,
                    IsActive = true
                };

                _context.Stalls.Add(stall);

                await _context.SaveChangesAsync();
            }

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
