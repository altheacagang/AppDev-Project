using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class StallsController : Controller
    {
        public IActionResult Index() => View();

        public IActionResult Details(int? id) => View();
    }
}