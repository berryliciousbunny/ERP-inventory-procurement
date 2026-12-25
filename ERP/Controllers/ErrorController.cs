using InventoryProcurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;

[AllowAnonymous, IgnoreAntiforgeryToken]
public class ErrorController : Controller
{
    [Route("/Error/{code:int}")]
    public IActionResult Index(int code)
    {
        Response.StatusCode = code is >= 400 and < 600 ? code : 404;
        return View(code switch
        {
            400 => new ErrorViewModel("This page is out of date", "Nothing was saved. Go back to your panel and try again."),
            403 => new ErrorViewModel("You don't have access to this", "Your account's role doesn't include this page or action."),
            >= 500 => new ErrorViewModel("Something went wrong", "The change may not have been saved. Check your panel before trying again. If this keeps happening, check that the database is running."),
            _ => new ErrorViewModel("Page not found", "There is nothing at this address.")
        });
    }
}
