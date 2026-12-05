using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MVCAssignment.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    // Protected destination reserved for the admin dashboard.
    [HttpGet]
    public IActionResult Index() => View();
}
