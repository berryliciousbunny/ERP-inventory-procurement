namespace InventoryProcurement.Models;

public class Item
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Unit { get; set; }
    public decimal ReorderPoint { get; set; }
    public bool Active { get; set; } = true;
}

public class Warehouse
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
}

public class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Contact { get; set; }
    public bool Active { get; set; } = true;
}

public class Requisition
{
    public const string Pending = "Pending", Approved = "Approved", Rejected = "Rejected";
    public int Id { get; set; }
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public DateOnly NeededDate { get; set; }
    public required string Reason { get; set; }
    public string Status { get; set; } = Pending;
    public string? DecisionReason { get; set; }
    public required string RequesterId { get; set; }
    public required string Requester { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public int RequisitionId { get; set; }
    public int SupplierId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public required string Currency { get; set; }
    public decimal Received { get; set; }
}

public class Movement
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int WarehouseId { get; set; }
    public decimal Quantity { get; set; }
    public required string Type { get; set; }
    public required string Reference { get; set; }
    public required string Actor { get; set; }
    public DateTime Time { get; set; }
}

public class Event
{
    public int Id { get; set; }
    public required string Action { get; set; }
    public required string Reference { get; set; }
    public required string Actor { get; set; }
    public DateTime Time { get; set; }
}

/// <summary>The signed-in user who performs an operation.</summary>
public record Actor(string Id, string Name);

/// <summary>Read-only copy of the workspace used to draw the panels.</summary>
public class InventoryData
{
    public static readonly InventoryData Empty = new() { Items = [], Warehouses = [], Suppliers = [], Requisitions = [], Orders = [], Movements = [], Events = [], Balances = [] };

    public required List<Item> Items { get; init; }
    public required List<Warehouse> Warehouses { get; init; }
    public required List<Supplier> Suppliers { get; init; }
    public required List<Requisition> Requisitions { get; init; }
    public required List<Order> Orders { get; init; }
    public required List<Movement> Movements { get; init; }
    public required List<Event> Events { get; init; }
    public required Dictionary<(int Item, int Warehouse), decimal> Balances { get; init; }

    public decimal Balance(int item, int warehouse) => Balances.GetValueOrDefault((item, warehouse));
    public decimal Unallocated(Requisition r) => r.Quantity - Orders.Where(o => o.RequisitionId == r.Id).Sum(o => o.Quantity);
    public IEnumerable<(Item Item, Warehouse Warehouse, decimal Quantity)> Stock() =>
        from i in Items from w in Warehouses select (i, w, Balance(i.Id, w.Id));
    public bool IsLow((Item Item, Warehouse Warehouse, decimal Quantity) s) => s.Item.Active && s.Quantity < s.Item.ReorderPoint;
    public string ItemName(int id) => Items.FirstOrDefault(x => x.Id == id)?.Name ?? "";
    public string ItemCode(int id) => Items.FirstOrDefault(x => x.Id == id)?.Code ?? "?";
    public string WarehouseCode(int id) => Warehouses.FirstOrDefault(x => x.Id == id)?.Code ?? "?";
    public string OrderItemCode(Order o) => ItemCode(Requisitions.FirstOrDefault(r => r.Id == o.RequisitionId)?.ItemId ?? 0);
}
