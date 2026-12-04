using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class MapController : Controller
    {
        public IActionResult Index()
        {
            return View("LagoonMap");
        }

        public IActionResult LagoonMap()
        {
            return View();
        }
    }
}