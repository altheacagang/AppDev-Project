using LaGilap.Models;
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

        [HttpPost]
        public async Task<IActionResult> Register(
            string SelectedRole,
            string FullName,
            string Email,
            string Password,
            string ConfirmPassword,
            string? StudentNumber,
            string? StallName)
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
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
                Email = Email
            };

            var createResult = await _userManager.CreateAsync(user, Password);
            if (!createResult.Succeeded)
            {
                foreach (var error in createResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View();
            }

            if (!string.IsNullOrWhiteSpace(SelectedRole) &&
                await _userManager.IsInRoleAsync(user, SelectedRole) == false)
            {
              
                if (SelectedRole is "Student" or "Owner" or "Latag")
                {
                    await _userManager.AddToRoleAsync(user, SelectedRole);
                }
            }

                await _signInManager.SignInAsync(user, isPersistent: false);

            if (SelectedRole == "Owner")
            {
                return RedirectToAction("Index", "Owner");
            }

            if (SelectedRole == "Student")
            {
                return RedirectToAction("Verification", "Account");
            }

            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        public async Task<IActionResult> Login(string Email, string Password, string? AdminKeyCode, bool RememberMe = false)
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                return View();
            }

            var signInResult = await _signInManager.PasswordSignInAsync(
                Email,
                Password,
                isPersistent: RememberMe,
                lockoutOnFailure: false);

            if (!signInResult.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View();
            }

            var user = await _userManager.FindByEmailAsync(Email);
            var isAdmin = user != null && await _userManager.IsInRoleAsync(user, "Admin");

            if (isAdmin ||
                !string.IsNullOrWhiteSpace(AdminKeyCode) ||
                Email.Contains("admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("StudentVerifications", "Admin");
            }

            if (user != null && await _userManager.IsInRoleAsync(user, "Owner"))
            {
                return RedirectToAction("Index", "Owner");
            }

                return RedirectToAction("Index", "Home");
            }

        [HttpGet]
        public async Task<IActionResult> Verification()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var user = await _userManager.GetUserAsync(User);
                ViewBag.UserEmail = user?.Email;
                ViewBag.UserName = user?.UserName;
            }

            return View();
        }

        // ---------- Login ----------
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _signInManager.PasswordSignInAsync(
                model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return LocalRedirect(returnUrl);

                return RedirectToAction("Index", "Home");
            }

            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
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