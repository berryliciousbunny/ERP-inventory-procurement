using InventoryProcurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;

public class AccountController(SignInManager<AppUser> signIn, UserManager<AppUser> users) : Controller
{
    [AllowAnonymous]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View();

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(string? username, string? password)
    {
        var user = await users.FindByNameAsync(username ?? "");
        if (user is { Active: true } && (await signIn.PasswordSignInAsync(user, password ?? "", isPersistent: false, lockoutOnFailure: true)).Succeeded)
            return RedirectToAction("Index", "Home");
        // One message for every cause, so the page does not reveal which accounts exist.
        ViewData["Error"] = "The username or password is incorrect, or the account is disabled or temporarily locked.";
        ViewData["Username"] = username;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        TempData["Message"] = "You have been logged out.";
        return RedirectToAction(nameof(Login));
    }

    public IActionResult Password() => View();

    [HttpPost]
    public async Task<IActionResult> Password(string? current, string? password, string? repeat)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        if (password != repeat) { ViewData["Error"] = "The new passwords do not match."; return View(); }
        var result = await users.ChangePasswordAsync(user, current ?? "", password ?? "");
        if (!result.Succeeded) { ViewData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description)); return View(); }
        await signIn.RefreshSignInAsync(user);
        TempData["Message"] = "Password changed.";
        return RedirectToAction("Index", "Home");
    }
}
