namespace InventoryProcurement.Models;

public record Page(string Action, string Label, string Icon, string About);

/// <summary>The pages each role has, in menu order.</summary>
public static class Pages
{
    private static readonly Page Home = new("Index", "Home", "home", "Your overview");
    private static readonly Page Actions = new("Actions", "Actions", "bolt", "Everything you can do");
    private static readonly Page Stock = new("Stock", "Stock", "box", "What is in each warehouse");
    private static readonly Page Suppliers = new("Suppliers", "Suppliers", "truck", "Who you buy from");

    private static readonly Dictionary<string, Page[]> ByRole = new()
    {
        [Roles.Admin] = [Home, Actions, new("Accounts", "Accounts", "users", "Who can log in, and their roles"), new("Items", "Items", "tag", "What you keep in stock"),
            new("Warehouses", "Warehouses", "building", "Where stock is kept"), Suppliers, new("Activity", "Activity", "clock", "The latest changes and who made them")],
        [Roles.Employer] = [Home, Actions, new("Requests", "Requests", "inbox", "What your team has asked for"), new("Orders", "Orders", "cart", "Purchase orders and what has arrived"),
            Stock, Suppliers, new("History", "History", "clock", "The latest stock movements")],
        [Roles.Employee] = [Home, Actions, new("Requests", "My requests", "inbox", "What you have asked for"), new("Deliveries", "Deliveries", "truck", "Orders that are on their way"), Stock]
    };

    public static Page[] For(string role) => ByRole[role];
}
