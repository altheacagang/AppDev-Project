using LaGilap.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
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
            string? StallName)
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError(string.Empty, "Email and password are required.");
                return View();
            }

            // Only Student or Owner can self-register. Never Admin (checked on the server).
            if (SelectedRole != "Student" && SelectedRole != "Owner")
            {
                ModelState.AddModelError(string.Empty, "Please choose Student or Stall Owner.");
                return View();
            }

            if (Password != ConfirmPassword)
            {
                ModelState.AddModelError(string.Empty, "Passwords do not match.");
                return View();
            }

            var user = new ApplicationUser
            {
                UserName = Email,
                Email = Email,
                FullName = FullName ?? string.Empty,
                ContactNumber = ContactNumber,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, Password);
            if (!createResult.Succeeded)
            {
                foreach (var error in createResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View();
            }

            await _userManager.AddToRoleAsync(user, SelectedRole);
            await _signInManager.SignInAsync(user, isPersistent: false);

            if (SelectedRole == "Owner")
                return RedirectToAction("Index", "Owner");

            return RedirectToAction("Verification", "Account");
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
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View();
            }

            var result = await _signInManager.PasswordSignInAsync(
                Email, Password, isPersistent: RememberMe, lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                // Same message for every failure, so it never reveals whether the account exists
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View();
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            // Redirect by the user's REAL role from the database
            var user = await _userManager.FindByEmailAsync(Email);
            if (user != null)
            {
                if (await _userManager.IsInRoleAsync(user, "Admin"))
                    return RedirectToAction("StudentVerifications", "Admin");

                if (await _userManager.IsInRoleAsync(user, "Owner"))
                    return RedirectToAction("Index", "Owner");
            }

            return RedirectToAction("Index", "Home");
        }

        // ---------- Student verification page ----------
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Verification()
        {
            var user = await _userManager.GetUserAsync(User);
            ViewBag.UserEmail = user?.Email;
            ViewBag.UserName = user?.UserName;
            return View();
        }

        // ---------- Logout ----------
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        // ---------- Access denied ----------
        public IActionResult AccessDenied() => View();
    }
}