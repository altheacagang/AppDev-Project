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

        public VerificationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public class UploadIdViewModel
        {
            [Required(ErrorMessage = "Ilagay ang Student ID Number.")]
            [StringLength(30)]
            [Display(Name = "Student ID Number")]
            public string StudentIdNumber { get; set; } = string.Empty;

            [Required(ErrorMessage = "Pumili ng larawan ng Student ID.")]
            [Display(Name = "Student ID Image")]
            public IFormFile? IdImage { get; set; }
        }

        [HttpGet]
        public async Task<IActionResult> Upload()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var latestRequest = await _context.StudentVerifications
                .Where(v => v.UserId == user.Id)
                .OrderByDescending(v => v.SubmittedAt)
                .FirstOrDefaultAsync();

            ViewBag.LatestRequest = latestRequest;
            return View(new UploadIdViewModel
            {
                StudentIdNumber = latestRequest?.StudentIdNumber ?? string.Empty
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(UploadIdViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var latestRequest = await _context.StudentVerifications
                .Where(v => v.UserId == user.Id)
                .OrderByDescending(v => v.SubmittedAt)
                .FirstOrDefaultAsync();
            ViewBag.LatestRequest = latestRequest;

            if (!ModelState.IsValid || model.IdImage == null)
            {
                if (model.IdImage == null)
                    ModelState.AddModelError(nameof(model.IdImage), "Kailangan ng ID image.");
                return View(model);
            }

            var extension = Path.GetExtension(model.IdImage.FileName).ToLowerInvariant();
            var contentType = extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => null
            };
            if (contentType == null)
            {
                ModelState.AddModelError(nameof(model.IdImage), "JPG, JPEG, PNG, o WEBP lang ang pwede.");
                return View(model);
            }

            const long maxBytes = 5 * 1024 * 1024; // 5 MB
            if (model.IdImage.Length == 0 || model.IdImage.Length > maxBytes)
            {
                ModelState.AddModelError(nameof(model.IdImage), "Dapat hindi lalampas sa 5 MB ang file.");
                return View(model);
            }

            using var stream = new MemoryStream();
            await model.IdImage.CopyToAsync(stream);

            var verification = new StudentVerification
            {
                UserId = user.Id,
                StudentIdNumber = model.StudentIdNumber.Trim(),
                IdImagePath = $"{Guid.NewGuid()}{extension}", // file name only; the photo is in IdImage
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

            TempData["SuccessMessage"] = "Na-submit na ang Student ID mo at naka-Pending na para sa admin review.";
            return RedirectToAction(nameof(Upload));
        }
    }
}