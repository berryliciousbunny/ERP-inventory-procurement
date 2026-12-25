using System.Security.Claims;
using InventoryProcurement.Models;
using InventoryProcurement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;

/// <summary>Shared page handling for the three role panels. Each page is a view named after its action.</summary>
public abstract class PanelController(InventoryStore store) : Controller
{
    protected virtual Task<List<UserRow>> Users() => Task.FromResult(new List<UserRow>());

    protected async Task<IActionResult> Page()
    {
        var data = await store.Snapshot();
        return View(new Panel(data, await Users(), User.FindFirstValue(ClaimTypes.NameIdentifier)!, User.Identity!.Name!));
    }

    public Task<IActionResult> Index() => Page();
    public IActionResult Actions() => View("Actions", Forms.Menu(ControllerContext.ActionDescriptor.ControllerName));
}

[Authorize(Roles = Roles.Admin)]
public class AdminController(InventoryStore store, AccountService accounts) : PanelController(store)
{
    protected override Task<List<UserRow>> Users() => accounts.List();
    public Task<IActionResult> Accounts() => Page();
    public Task<IActionResult> Items() => Page();
    public Task<IActionResult> Warehouses() => Page();
    public Task<IActionResult> Suppliers() => Page();
    public Task<IActionResult> Activity() => Page();
}

[Authorize(Roles = Roles.Employer)]
public class EmployerController(InventoryStore store) : PanelController(store)
{
    public Task<IActionResult> Requests() => Page();
    public Task<IActionResult> Orders() => Page();
    public Task<IActionResult> Stock() => Page();
    public Task<IActionResult> Suppliers() => Page();
    public Task<IActionResult> History() => Page();
}

[Authorize(Roles = Roles.Employee)]
public class EmployeeController(InventoryStore store) : PanelController(store)
{
    public Task<IActionResult> Requests() => Page();
    public Task<IActionResult> Deliveries() => Page();
    public Task<IActionResult> Stock() => Page();
}
