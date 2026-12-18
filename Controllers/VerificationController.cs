
using LaGilap.Data;
using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Student")]
    public class VerificationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        public VerificationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        public class UploadIdViewModel
        {
            [Required(ErrorMessage = "Please enter your Student ID Number.")]
            [StringLength(30)]
            [Display(Name = "Student ID Number")]
            public string StudentIdNumber { get; set; } = string.Empty;

            [Required(ErrorMessage = "Please upload your Student ID or COR.")]
            [Display(Name = "Student ID or COR")]
            public IFormFile? IdImage { get; set; }
        }

        // Get the latest verification request
        private async Task<StudentVerification?> GetLatestRequest(string userId)
        {
            return await _context.StudentVerifications
                .Where(v => v.UserId == userId)
                .OrderByDescending(v => v.SubmittedAt)
                .ThenByDescending(v => v.VerificationId)
                .FirstOrDefaultAsync();
        }

        // Display the upload form
        [HttpGet]
        public async Task<IActionResult> Upload()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Challenge();

            var latestRequest = await GetLatestRequest(user.Id);

            // Pending and approved students cannot submit again
            if (latestRequest != null &&
                latestRequest.Status != VerificationStatus.Rejected)
            {
                return RedirectToAction("Verification", "Account");
            }

            ViewBag.LatestRequest = latestRequest;
            ViewBag.FullName = user.FullName;
            ViewBag.Email = user.Email;

            return View(new UploadIdViewModel
            {
                StudentIdNumber =
                    latestRequest?.StudentIdNumber ?? string.Empty
            });
        }

        // Submit or resubmit verification
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(UploadIdViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Challenge();

            var latestRequest = await GetLatestRequest(user.Id);

            ViewBag.LatestRequest = latestRequest;
            ViewBag.FullName = user.FullName;
            ViewBag.Email = user.Email;

            // Prevent duplicate submissions
            if (latestRequest != null &&
                latestRequest.Status != VerificationStatus.Rejected)
            {
                return RedirectToAction("Verification", "Account");
            }

            if (!ModelState.IsValid || model.IdImage == null)
            {
                return View(model);
            }

            // Allowed file formats
            var allowedExtensions = new[]
            {
                ".jpg",
                ".jpeg",
                ".png",
                ".webp",
                ".pdf"
            };

            var extension = Path.GetExtension(
                model.IdImage.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                ModelState.AddModelError(
                    nameof(model.IdImage),
                    "Only JPG, JPEG, PNG, WEBP, and PDF files are allowed.");

                return View(model);
            }

            // Maximum file size: 5 MB
            const long maxBytes = 5 * 1024 * 1024;

            if (model.IdImage.Length == 0 ||
                model.IdImage.Length > maxBytes)
            {
                ModelState.AddModelError(
                    nameof(model.IdImage),
                    "The file must not be empty or exceed 5 MB.");

                return View(model);
            }

            // Basic file signature validation
            using (var input = model.IdImage.OpenReadStream())
            {
                var header = new byte[12];
                int count = await input.ReadAtLeastAsync(
                    header, header.Length, false);

                bool validFile = extension switch
                {
                    ".jpg" or ".jpeg" =>
                        count >= 3 &&
                        header[0] == 0xFF &&
                        header[1] == 0xD8 &&
                        header[2] == 0xFF,

                    ".png" =>
                        count >= 8 &&
                        header.Take(8).SequenceEqual(
                            new byte[] {
                                137, 80, 78, 71, 13, 10, 26, 10
                            }),

                    ".pdf" =>
                        count >= 5 &&
                        System.Text.Encoding.ASCII
                            .GetString(header, 0, 5) == "%PDF-",

                    ".webp" =>
                        count >= 12 &&
                        System.Text.Encoding.ASCII
                            .GetString(header, 0, 4) == "RIFF" &&
                        System.Text.Encoding.ASCII
                            .GetString(header, 8, 4) == "WEBP",

                    _ => false
                };

                if (!validFile)
                {
                    ModelState.AddModelError(
                        nameof(model.IdImage),
                        "The uploaded file does not match its file format.");

                    return View(model);
                }
            }

            // Store the file privately
            var uploadFolder = Path.Combine(
                _environment.ContentRootPath,
                "App_Data",
                "StudentIds");

            Directory.CreateDirectory(uploadFolder);

            var fileName =
                $"{user.Id}_{Guid.NewGuid():N}{extension}";

            var fullPath = Path.Combine(
                uploadFolder, fileName);

            await using (var stream =
                new FileStream(fullPath, FileMode.CreateNew))
            {
                await model.IdImage.CopyToAsync(stream);
            }

            // Create a new pending verification request
            var verification = new StudentVerification
            {
                UserId = user.Id,
                StudentIdNumber = model.StudentIdNumber.Trim(),
                IdImagePath = fileName,
                Status = VerificationStatus.Pending,
                SubmittedAt = DateTime.UtcNow,
                RejectionReason = null,
                ReviewedById = null,
                ReviewedAt = null
            };

            _context.StudentVerifications.Add(verification);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Your application has been submitted for admin verification.";

            return RedirectToAction("Verification", "Account");
        }
    }
}
