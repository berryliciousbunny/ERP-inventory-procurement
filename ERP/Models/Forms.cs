using System.Globalization;
namespace InventoryProcurement.Models;

/// <param name="Quantity">Fills in the quantity field when this choice is selected.</param>
public record Choice(string Value, string Label, string? Quantity = null);
public record Field(string Name, string Label, string Type = "text", List<Choice>? Options = null, string? Default = null, bool Required = true, string? Hint = null);
/// <param name="Page">The page to show after saving.</param>
public record FormSpec(string Operation, string Title, string About, string Icon, string Page, List<Field> Fields);
public record Panel(InventoryData Data, List<UserRow> Users, string UserId, string UserName);
public record FormPage(FormSpec Form, string Role, Dictionary<string, string> Values);

/// <summary>Defines which operations each role may run and the form for each one.</summary>
public static class Forms
{
    // The server checks this table on every post, so hiding a form is never the only protection.
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        [Roles.Admin] = ["user-add", "user-role", "user-active", "user-password", "item", "item-active", "warehouse", "supplier", "supplier-active", "seed"],
        [Roles.Employer] = ["decide", "order", "adjust", "supplier", "supplier-active"],
        [Roles.Employee] = ["request", "receive", "issue", "transfer"]
    };

    public const string Other = "Other";
    private static readonly string[] Units = ["each", "box", "pack", "roll", "ream", "bottle", "bag", "pallet", "pair", "set", "kg", "g", "litre", "ml", "metre", "cm"];
    private static readonly string[] Currencies = ["USD", "EUR", "GBP", "AUD", "CAD", "CHF", "CNY", "HKD", "INR", "JPY", "KRW", "MYR", "NZD", "PHP", "SGD", "THB", "TWD", "VND"];

    public static bool IsAllowed(string role, string? operation) =>
        operation is not null && Allowed.TryGetValue(role, out var list) && list.Contains(operation);

    public static string Number(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>Menu entries for a role. They need no data, so every page can show them.</summary>
    public static List<FormSpec> Menu(string role) => For(role, InventoryData.Empty, []);

    public static List<FormSpec> For(string role, InventoryData d, List<UserRow> users) =>
        Build(d, users).Where(f => IsAllowed(role, f.Operation)).OrderBy(f => Array.IndexOf(Allowed[role], f.Operation)).ToList();

    private static List<FormSpec> Build(InventoryData d, List<UserRow> users)
    {
        static List<Choice> List(params string[] values) => values.Select(v => new Choice(v, v)).ToList();
        static string State(bool active) => active ? "Active" : "Inactive";
        Field Status(string on = "Active", string off = "Inactive") => new("active", "New status", "select", [new("true", on), new("false", off)]);
        Field Item() => new("item", "Item", "select", d.Items.Where(x => x.Active).Select(x => new Choice(x.Id.ToString(), $"{x.Code} · {x.Name} ({x.Unit})")).ToList());
        Field Warehouse(string name = "wh", string label = "Warehouse") => new(name, label, "select", d.Warehouses.Select(x => new Choice(x.Id.ToString(), $"{x.Code} · {x.Name}")).ToList());
        Field Qty() => new("qty", "Quantity", "number");
        Field User() => new("id", "Account", "select", users.Select(u => new Choice(u.Id, $"{u.Name} · {u.Role}{(u.Active ? "" : " · Disabled")}")).ToList());
        Field Role(string label) => new("role", label, "select", List(Roles.All));
        Field Password(string label) => new("password", label, "password", Hint: "At least 10 characters, with upper case, lower case and a digit.");
        Field Reason(string label, params string[] reasons) => new("reason", label, "select", List([.. reasons, Other]));
        Field Note(string label = "Note") => new("note", label, Required: false, Hint: "Optional, unless you chose Other.");
        List<Choice> Requests(string state) => d.Requisitions.Where(x => x.Status == state && d.Unallocated(x) > 0)
            .Select(x => new Choice(x.Id.ToString(), $"REQ-{x.Id} · {d.ItemCode(x.ItemId)} · {Number(d.Unallocated(x))} · {x.Requester}", Number(d.Unallocated(x)))).ToList();
        return
        [
            new("user-add", "Add an account", "Create a login for someone new", "users", "Accounts", [new("username", "Username"), Role("Role"), Password("Password")]),
            new("user-role", "Change a role", "Move someone to a different panel", "users", "Accounts", [User(), Role("New role")]),
            new("user-active", "Enable or disable an account", "Control who can log in", "users", "Accounts", [User(), Status("Enabled", "Disabled")]),
            new("user-password", "Reset a password", "Set a new password for someone", "key", "Accounts", [User(), Password("New password")]),
            new("item", "Add an item", "Something new to keep in stock", "tag", "Items", [new("code", "Item code", Hint: "A short unique code, such as ITM-010."), new("name", "Name"), new("unit", "Counted in", "select", List(Units)), new("reorder", "Reorder point", "number", Default: "0", Hint: "Stock below this number is shown as low.")]),
            new("item-active", "Change an item's status", "Stop or restart using an item", "tag", "Items", [new("id", "Item", "select", d.Items.Select(x => new Choice(x.Id.ToString(), $"{x.Code} · {x.Name} · {State(x.Active)}")).ToList()), Status()]),
            new("warehouse", "Add a warehouse", "A new place to keep stock", "building", "Warehouses", [new("code", "Warehouse code", Hint: "A short unique code, such as NORTH."), new("name", "Name")]),
            new("supplier", "Add a supplier", "Someone new to buy from", "truck", "Suppliers", [new("name", "Name"), new("contact", "Contact", Hint: "An email address or phone number.")]),
            new("supplier-active", "Change a supplier's status", "Stop or restart buying from a supplier", "truck", "Suppliers", [new("id", "Supplier", "select", d.Suppliers.Select(x => new Choice(x.Id.ToString(), $"{x.Name} · {State(x.Active)}")).ToList()), Status()]),
            new("request", "Request an item", "Ask your manager to buy something", "inbox", "Requests", [Item(), Qty(), new("date", "Needed by", "date", Default: DateTime.Today.ToString("yyyy-MM-dd")), Reason("Why do you need it?", "Running low", "Out of stock", "New project", "Replacement", "Customer order"), Note()]),
            new("decide", "Approve or reject a request", "Answer what your team has asked for", "check", "Requests", [new("id", "Request", "select", Requests(Requisition.Pending)), new("decision", "Decision", "select", [new("approve", "Approve"), new("reject", "Reject")]), new("reason", "Reason", "select", List("Within budget", "Urgent need", "Over budget", "Not needed now", "Already in stock", "Needs more detail", Other), Required: false, Hint: "Required when you reject."), Note()]),
            new("order", "Create a purchase order", "Order an approved request from a supplier", "cart", "Orders", [new("id", "Approved request", "select", Requests(Requisition.Approved)), new("supplier", "Supplier", "select", d.Suppliers.Where(x => x.Active).Select(x => new Choice(x.Id.ToString(), x.Name)).ToList()), Qty(), new("price", "Price for one", "number"), new("currency", "Currency", "select", List(Currencies), Default: "USD")]),
            new("receive", "Receive a delivery", "Add goods that have arrived to stock", "truck", "Deliveries", [new("id", "Order", "select", d.Orders.Where(x => x.Received < x.Quantity).Select(x => new Choice(x.Id.ToString(), $"PO-{x.Id} · {d.OrderItemCode(x)} · {Number(x.Quantity - x.Received)} still to come", Number(x.Quantity - x.Received))).ToList()), Warehouse(label: "Put it in"), Qty()]),
            new("issue", "Issue stock", "Hand items out of a warehouse", "box", "Stock", [Item(), Warehouse(label: "Take it from"), Qty(), Reason("What is it for?", "Team use", "Customer order", "Project", "Sample"), Note("Note or reference number")]),
            new("transfer", "Move stock", "Send items from one warehouse to another", "swap", "Stock", [Item(), Warehouse("from", "From"), Warehouse("to", "To"), Qty(), Reason("Why is it moving?", "Restocking", "Balancing stock", "Customer order", "Making space"), Note("Note or reference number")]),
            new("adjust", "Correct a stock count", "Fix a number that doesn't match the shelf", "edit", "Stock", [Item(), Warehouse(), new("direction", "Correction", "select", [new("add", "Add to stock"), new("remove", "Remove from stock")]), Qty(), Reason("What happened?", "Stock count", "Damaged", "Expired", "Lost", "Found", "Recorded wrongly"), Note()]),
            new("seed", "Load sample data", "Try the app with a few example records", "box", "Items", [])
        ];
    }
}
