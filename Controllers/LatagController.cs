using Microsoft.AspNetCore.Mvc;

namespace LaGilap.Controllers
{
    public class LatagController : Controller
    {
        public IActionResult Index() => View("Latag");
        public IActionResult Latag() => View();
        public IActionResult Dashboard() => View();
        public IActionResult BecomeSeller() => View();
    }
}