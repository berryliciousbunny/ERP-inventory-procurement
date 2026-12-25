using Microsoft.AspNetCore.Identity;
namespace InventoryProcurement.Models;

public class AppUser : IdentityUser
{
    public bool Active { get; set; } = true;
}

public static class Roles
{
    public const string Admin = "Admin", Employer = "Employer", Employee = "Employee";
    public static readonly string[] All = [Admin, Employer, Employee];
}

public record UserRow(string Id, string Name, string Role, bool Active);
