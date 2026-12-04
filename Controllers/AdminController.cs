using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class AdminController : Controller
    {
        public IActionResult StudentVerifications()
        {
            return View("StudentVerification");
        }
    }
}