using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class OwnerController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        public IActionResult StallInfo()
        {
            return View();
        }

        public IActionResult CreateMenu()
        {
            return View();
        }

        public IActionResult EditMenu(int id)
        {
            return View();
        }

        public IActionResult DeleteMenu(int id)
        {
            return View();
        }
    }
}
