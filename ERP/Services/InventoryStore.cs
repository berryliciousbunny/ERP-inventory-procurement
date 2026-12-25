using System.Globalization;
using InventoryProcurement.Data;
using InventoryProcurement.Models;
using Microsoft.EntityFrameworkCore;
namespace InventoryProcurement.Services;

public sealed class InventoryStore(ErpDb db)
{
    private const int HistoryRows = 200;

    public async Task<InventoryData> Snapshot() => new()
    {
        Items = await db.Items.AsNoTracking().OrderBy(x => x.Code).ToListAsync(),
        Warehouses = await db.Warehouses.AsNoTracking().OrderBy(x => x.Code).ToListAsync(),
        Suppliers = await db.Suppliers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
        Requisitions = await db.Requisitions.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync(),
        Orders = await db.Orders.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync(),
        Movements = await db.Movements.AsNoTracking().OrderByDescending(x => x.Id).Take(HistoryRows).ToListAsync(),
        Events = await db.Events.AsNoTracking().OrderByDescending(x => x.Id).Take(HistoryRows).ToListAsync(),
        Balances = await db.Movements.GroupBy(m => new { m.ItemId, m.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Quantity = g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(x => (x.ItemId, x.WarehouseId), x => x.Quantity)
    };

    public async Task<bool> IsEmpty() =>
        !(await db.Items.AnyAsync() || await db.Warehouses.AnyAsync() || await db.Suppliers.AnyAsync());

    /// <summary>
    /// Runs one change in a transaction. The lock makes changes run one at a time across all
    /// application instances, so a balance cannot change between checking it and posting to it.
    /// </summary>
    private async Task Change(Func<Task> action)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = 'inventory', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
                IF @result < 0 RAISERROR('Another change is taking too long.', 16, 1);
                """);
            await action();
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private static string Required(string? s, string label)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 250) throw new ArgumentException(label + " is required and must be at most 250 characters.");
        return s.Trim();
    }

    private static decimal Positive(decimal q)
    {
        if (q <= 0 || q > 1000000000 || decimal.Round(q, 4) != q) throw new ArgumentException("Enter a positive value up to 1 billion with at most 4 decimal places.");
        return q;
    }

    private async Task ItemFor(int id) { if (!await db.Items.AnyAsync(x => x.Id == id && x.Active)) throw new ArgumentException("Active item not found."); }
    private async Task WarehouseFor(int id) { if (!await db.Warehouses.AnyAsync(x => x.Id == id)) throw new ArgumentException("Warehouse not found."); }
    private Task<decimal> Balance(int item, int wh) => db.Movements.Where(m => m.ItemId == item && m.WarehouseId == wh).SumAsync(m => m.Quantity);
    private Task<decimal> Ordered(int req) => db.Orders.Where(o => o.RequisitionId == req).SumAsync(o => o.Quantity);

    private void Log(string action, string reference, Actor actor) =>
        db.Events.Add(new Event { Action = action, Reference = reference, Actor = actor.Name, Time = DateTime.UtcNow });
    private void Move(int item, int wh, decimal q, string type, string reference, Actor actor) =>
        db.Movements.Add(new Movement { ItemId = item, WarehouseId = wh, Quantity = q, Type = type, Reference = reference, Actor = actor.Name, Time = DateTime.UtcNow });

    public Task AddItem(string code, string name, string unit, decimal reorder, Actor actor) => Change(async () =>
    {
        code = Required(code, "Code").ToUpperInvariant();
        if (await db.Items.AnyAsync(x => x.Code == code)) throw new ArgumentException("Duplicate item code.");
        if (reorder != 0) Positive(reorder);
        db.Items.Add(new Item { Code = code, Name = Required(name, "Name"), Unit = Required(unit, "Unit"), ReorderPoint = reorder });
        Log("Item added", code, actor);
    });

    public Task SetItemActive(int id, bool active, Actor actor) => Change(async () =>
    {
        var item = await db.Items.FindAsync(id) ?? throw new ArgumentException("Item not found.");
        item.Active = active;
        Log(active ? "Item activated" : "Item deactivated", item.Code, actor);
    });

    public Task AddWarehouse(string code, string name, Actor actor) => Change(async () =>
    {
        code = Required(code, "Code").ToUpperInvariant();
        if (await db.Warehouses.AnyAsync(x => x.Code == code)) throw new ArgumentException("Duplicate warehouse code.");
        db.Warehouses.Add(new Warehouse { Code = code, Name = Required(name, "Name") });
        Log("Warehouse added", code, actor);
    });

    public Task AddSupplier(string name, string contact, Actor actor) => Change(() =>
    {
        name = Required(name, "Name");
        db.Suppliers.Add(new Supplier { Name = name, Contact = Required(contact, "Contact") });
        Log("Supplier added", name, actor);
        return Task.CompletedTask;
    });

    public Task SetSupplierActive(int id, bool active, Actor actor) => Change(async () =>
    {
        var supplier = await db.Suppliers.FindAsync(id) ?? throw new ArgumentException("Supplier not found.");
        supplier.Active = active;
        Log(active ? "Supplier activated" : "Supplier deactivated", supplier.Name, actor);
    });

    public Task Request(int item, decimal qty, string date, string reason, Actor actor) => Change(async () =>
    {
        await ItemFor(item); Positive(qty);
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var needed) || needed < DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Needed date must be today or later.");
        var r = new Requisition { ItemId = item, Quantity = qty, NeededDate = needed, Reason = Required(reason, "Reason"), RequesterId = actor.Id, Requester = actor.Name };
        db.Requisitions.Add(r);
        await db.SaveChangesAsync();
        Log("Submitted", "REQ-" + r.Id, actor);
    });

    public Task Decide(int id, bool approve, string? reason, Actor actor) => Change(async () =>
    {
        var r = await db.Requisitions.SingleOrDefaultAsync(x => x.Id == id && x.Status == Requisition.Pending) ?? throw new ArgumentException("Pending request not found.");
        // Matters when an account's role changes after it submitted a request.
        if (r.RequesterId == actor.Id) throw new ArgumentException("You cannot decide your own request.");
        r.DecisionReason = approve && string.IsNullOrWhiteSpace(reason) ? null : Required(reason, approve ? "Reason" : "Rejection reason");
        r.Status = approve ? Requisition.Approved : Requisition.Rejected;
        Log(r.Status, "REQ-" + id, actor);
    });

    public Task CreateOrder(int req, int supplier, decimal qty, decimal price, string currency, Actor actor) => Change(async () =>
    {
        var r = await db.Requisitions.SingleOrDefaultAsync(x => x.Id == req && x.Status == Requisition.Approved) ?? throw new ArgumentException("Approved request not found.");
        await ItemFor(r.ItemId);
        if (!await db.Suppliers.AnyAsync(x => x.Id == supplier && x.Active)) throw new ArgumentException("Active supplier not found.");
        Positive(qty); Positive(price);
        if (qty > r.Quantity - await Ordered(req)) throw new ArgumentException("Quantity exceeds unallocated approval.");
        currency = Required(currency, "Currency").ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(c => c >= 'A' && c <= 'Z')) throw new ArgumentException("Use a three-letter currency code.");
        var o = new Order { RequisitionId = req, SupplierId = supplier, Quantity = qty, UnitPrice = price, Currency = currency };
        db.Orders.Add(o);
        await db.SaveChangesAsync();
        Log("Created", "PO-" + o.Id, actor);
    });

    public Task Receive(int order, int wh, decimal qty, Actor actor) => Change(async () =>
    {
        var o = await db.Orders.FindAsync(order) ?? throw new ArgumentException("Order not found.");
        var item = await db.Requisitions.Where(x => x.Id == o.RequisitionId).Select(x => x.ItemId).SingleAsync();
        // Goods already on order can still arrive after the item is deactivated.
        await WarehouseFor(wh); Positive(qty);
        if (qty > o.Quantity - o.Received) throw new ArgumentException("Receipt exceeds outstanding quantity.");
        o.Received += qty;
        Move(item, wh, qty, "Receipt", "PO-" + order, actor); Log("Received", "PO-" + order, actor);
    });

    public Task Issue(int item, int wh, decimal qty, string reference, Actor actor) => Change(async () =>
    {
        await ItemFor(item); await WarehouseFor(wh); Positive(qty);
        if (await Balance(item, wh) < qty) throw new ArgumentException("Insufficient stock.");
        reference = Required(reference, "Reference");
        Move(item, wh, -qty, "Issue", reference, actor); Log("Issued", reference, actor);
    });

    public Task Transfer(int item, int from, int to, decimal qty, string reference, Actor actor) => Change(async () =>
    {
        await ItemFor(item); await WarehouseFor(from); await WarehouseFor(to); Positive(qty);
        if (from == to) throw new ArgumentException("Warehouses must differ.");
        if (await Balance(item, from) < qty) throw new ArgumentException("Insufficient source stock.");
        reference = Required(reference, "Reference");
        Move(item, from, -qty, "Transfer out", reference, actor); Move(item, to, qty, "Transfer in", reference, actor); Log("Transferred", reference, actor);
    });

    public Task Adjust(int item, int wh, decimal difference, string reason, Actor actor) => Change(async () =>
    {
        await ItemFor(item); await WarehouseFor(wh); Positive(Math.Abs(difference));
        if (await Balance(item, wh) + difference < 0) throw new ArgumentException("Adjustment would make stock negative.");
        reason = Required(reason, "Reason");
        Move(item, wh, difference, "Adjustment", reason, actor); Log("Adjusted", reason, actor);
    });

    public Task RecordAccountChange(string action, string account, Actor actor) => Change(() =>
    {
        Log(action, account, actor);
        return Task.CompletedTask;
    });

    public Task Seed(Actor actor) => Change(async () =>
    {
        if (!await IsEmpty()) throw new ArgumentException("Sample data requires an empty workspace.");
        var paper = new Item { Code = "ITM-001", Name = "Office paper", Unit = "box", ReorderPoint = 10 };
        var tape = new Item { Code = "ITM-002", Name = "Packing tape", Unit = "roll", ReorderPoint = 15 };
        var main = new Warehouse { Code = "MAIN", Name = "Main warehouse" };
        db.AddRange(paper, tape, main, new Warehouse { Code = "AUX", Name = "Annex" }, new Supplier { Name = "Example Supplies", Contact = "orders@example.test" });
        await db.SaveChangesAsync();
        Move(paper.Id, main.Id, 25, "Opening", "DEMO", actor); Move(tape.Id, main.Id, 8, "Opening", "DEMO", actor); Log("Seeded", "DEMO", actor);
    });
}
