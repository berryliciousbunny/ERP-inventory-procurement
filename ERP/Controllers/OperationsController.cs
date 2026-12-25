using System.Globalization;
using System.Security.Claims;
using InventoryProcurement.Models;
using InventoryProcurement.Services;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;

/// <summary>Shows the form for one operation and runs it.</summary>
public class OperationsController(InventoryStore store, AccountService accounts) : Controller
{
    private string S(string key) => Request.Form[key].ToString();
    private int I(string key) => int.TryParse(S(key), out int v) ? v : throw new ArgumentException("Select a valid " + key + ".");
    private decimal N(string key) => decimal.TryParse(S(key), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal v) ? v : throw new ArgumentException("Enter a valid " + key + ".");
    private bool Is(string key, string yes, string no) => S(key) == yes || (S(key) == no ? false : throw new ArgumentException("Select a valid " + key + "."));

    /// <summary>Joins the chosen reason and the note, such as "Damaged: water leak".</summary>
    private string Reason()
    {
        string reason = S("reason"), note = S("note").Trim();
        if (reason == Forms.Other && note == "") throw new ArgumentException("Add a note when you choose Other.");
        return reason == "" || note == "" ? reason + note : reason + ": " + note;
    }

    private string? RoleFor(string? operation) => Roles.All.FirstOrDefault(role => User.IsInRole(role) && Forms.IsAllowed(role, operation));

    /// <summary>Values in the address, such as ?id=3, preselect the matching fields.</summary>
    [HttpGet]
    public async Task<IActionResult> Form(string? operation)
    {
        if (RoleFor(operation) is not { } role) return Forbid();
        return await FormView(operation!, role, Request.Query.ToDictionary(x => x.Key, x => x.Value.ToString()));
    }

    private async Task<IActionResult> FormView(string operation, string role, Dictionary<string, string> values)
    {
        var data = await store.Snapshot();
        List<UserRow> users = role == Roles.Admin ? await accounts.List() : [];
        return View("Form", new FormPage(Forms.For(role, data, users).Single(f => f.Operation == operation), role, values));
    }

    [HttpPost]
    public async Task<IActionResult> Execute(string? operation)
    {
        if (RoleFor(operation) is not { } role) return Forbid();
        var actor = new Actor(User.FindFirstValue(ClaimTypes.NameIdentifier)!, User.Identity!.Name!);
        try
        {
            await (operation switch
            {
                "user-add" => accounts.Add(S("username"), S("role"), S("password"), actor),
                "user-role" => accounts.SetRole(S("id"), S("role"), actor),
                "user-active" => accounts.SetActive(S("id"), Is("active", "true", "false"), actor),
                "user-password" => accounts.ResetPassword(S("id"), S("password"), actor),
                "item" => store.AddItem(S("code"), S("name"), S("unit"), N("reorder"), actor),
                "item-active" => store.SetItemActive(I("id"), Is("active", "true", "false"), actor),
                "warehouse" => store.AddWarehouse(S("code"), S("name"), actor),
                "supplier" => store.AddSupplier(S("name"), S("contact"), actor),
                "supplier-active" => store.SetSupplierActive(I("id"), Is("active", "true", "false"), actor),
                "request" => store.Request(I("item"), N("qty"), S("date"), Reason(), actor),
                "decide" => store.Decide(I("id"), Is("decision", "approve", "reject"), Reason(), actor),
                "order" => store.CreateOrder(I("id"), I("supplier"), N("qty"), N("price"), S("currency"), actor),
                "receive" => store.Receive(I("id"), I("wh"), N("qty"), actor),
                "issue" => store.Issue(I("item"), I("wh"), N("qty"), Reason(), actor),
                "transfer" => store.Transfer(I("item"), I("from"), I("to"), N("qty"), Reason(), actor),
                "adjust" => store.Adjust(I("item"), I("wh"), Is("direction", "add", "remove") ? N("qty") : -N("qty"), Reason(), actor),
                "seed" => store.Seed(actor),
                _ => throw new ArgumentException("Unknown operation.")
            });
        }
        catch (ArgumentException e)
        {
            // Show the form again with what was entered, except passwords.
            ViewData["Error"] = e.Message;
            return await FormView(operation!, role, Request.Form.Where(x => x.Key != "password").ToDictionary(x => x.Key, x => x.Value.ToString()));
        }
        var form = Forms.Menu(role).Single(f => f.Operation == operation);
        TempData["Message"] = "Saved: " + form.Title.ToLowerInvariant() + ".";
        return RedirectToAction(form.Page, role);
    }
}
