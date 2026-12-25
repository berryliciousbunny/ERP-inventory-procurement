using InventoryProcurement.Models;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;

public class HomeController : Controller
{
    /// <summary>Sends each user to the panel for their role.</summary>
    public IActionResult Index()
    {
        var role = Roles.All.FirstOrDefault(User.IsInRole);
        return role is null ? StatusCode(403) : RedirectToAction("Index", role);
    }
}
