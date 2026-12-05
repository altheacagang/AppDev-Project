using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class TestAccessController : Controller
    {
        [Authorize]
        public IActionResult AnyUser() => Content("Any logged-in user: OK");

        [Authorize(Roles = "Admin")]
        public IActionResult AdminOnly() => Content("Admin page: OK");

        [Authorize(Roles = "Owner")]
        public IActionResult OwnerOnly() => Content("Owner page: OK");

        [Authorize(Roles = "Student")]
        public IActionResult StudentOnly() => Content("Student page: OK");

        [Authorize(Policy = "VerifiedStudent")]
        public IActionResult VerifiedStudentOnly() => Content("Verified student page: OK");
    }
}