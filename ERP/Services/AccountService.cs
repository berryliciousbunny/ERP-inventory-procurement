using InventoryProcurement.Data;
using InventoryProcurement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace InventoryProcurement.Services;

public sealed class AccountService(UserManager<AppUser> users, ErpDb db, InventoryStore store)
{
    public Task<List<UserRow>> List() =>
        (from u in db.Users
         join ur in db.UserRoles on u.Id equals ur.UserId
         join r in db.Roles on ur.RoleId equals r.Id
         orderby u.UserName
         select new UserRow(u.Id, u.UserName!, r.Name!, u.Active)).ToListAsync();

    public async Task Add(string name, string role, string password, Actor actor)
    {
        CheckRole(role);
        var user = new AppUser { UserName = name.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync();
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
        await tx.CommitAsync();
        await store.RecordAccountChange($"Account added as {role}", user.UserName, actor);
    }

    public async Task SetRole(string id, string role, Actor actor)
    {
        CheckRole(role);
        var user = await Other(id, actor);
        await using var tx = await db.Database.BeginTransactionAsync();
        Check(await users.RemoveFromRolesAsync(user, await users.GetRolesAsync(user)));
        Check(await users.AddToRoleAsync(user, role));
        Check(await users.UpdateSecurityStampAsync(user));
        await tx.CommitAsync();
        await store.RecordAccountChange($"Role changed to {role}", user.UserName!, actor);
    }

    public async Task SetActive(string id, bool active, Actor actor)
    {
        var user = await Other(id, actor);
        user.Active = active;
        // Changing the stamp ends the account's current sessions.
        Check(await users.UpdateSecurityStampAsync(user));
        await store.RecordAccountChange(active ? "Account enabled" : "Account disabled", user.UserName!, actor);
    }

    public async Task ResetPassword(string id, string password, Actor actor)
    {
        var user = await Other(id, actor);
        Check(await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password));
        Check(await users.SetLockoutEndDateAsync(user, null));
        await store.RecordAccountChange("Password reset", user.UserName!, actor);
    }

    // Admins cannot change their own account here, so the workspace always keeps a working admin.
    private async Task<AppUser> Other(string id, Actor actor)
    {
        if (id == actor.Id) throw new ArgumentException("You cannot change your own account here. To change your password, use the Password link.");
        return await users.FindByIdAsync(id) ?? throw new ArgumentException("Account not found.");
    }

    private static void CheckRole(string role)
    {
        if (!Roles.All.Contains(role)) throw new ArgumentException("Select a valid role.");
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
