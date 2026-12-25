using InventoryProcurement.Models;
using InventoryProcurement.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
namespace InventoryProcurement.Data;

public static class Startup
{
    /// <summary>Updates the database and creates any configured accounts that do not exist yet.</summary>
    public static async Task PrepareDatabase(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ErpDb>();
        for (int attempt = 1; ; attempt++)
        {
            try { await db.Database.MigrateAsync(); break; }
            catch (SqlException e) when (attempt < 30)
            {
                app.Logger.LogWarning("Database is not ready (attempt {Attempt}): {Message}", attempt, e.Message);
                await Task.Delay(2000);
            }
        }

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role)) Check(await roles.CreateAsync(new IdentityRole(role)));

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        foreach (var role in Roles.All)
        {
            var name = role.ToLowerInvariant();
            var password = app.Configuration[$"Seed:{role}Password"];
            if (string.IsNullOrEmpty(password) || await users.FindByNameAsync(name) is not null) continue;
            // One transaction, so a failure never leaves an account without a role.
            await using var tx = await db.Database.BeginTransactionAsync();
            var user = new AppUser { UserName = name };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, role));
            await tx.CommitAsync();
            app.Logger.LogInformation("Created the {Name} account.", name);
        }
        if (!await users.Users.AnyAsync())
            app.Logger.LogWarning("There are no accounts, so nobody can sign in. Set Seed:AdminPassword and restart.");

        if (app.Configuration.GetValue<bool>("Seed:SampleData"))
        {
            var store = scope.ServiceProvider.GetRequiredService<InventoryStore>();
            if (await store.IsEmpty()) await store.Seed(new Actor("", "system"));
        }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
