namespace InventoryProcurement.Models;
public record Item(int Id, string Code, string Name, string Unit, decimal ReorderPoint, bool Active);
public record Warehouse(int Id, string Code, string Name);
public record Supplier(int Id, string Name, string Contact, bool Active);
public record Requisition(int Id, int ItemId, decimal Quantity, string NeededDate, string Reason, string Status, string? DecisionReason);
public record Order(int Id, int RequisitionId, int SupplierId, decimal Quantity, decimal UnitPrice, string Currency, decimal Received);
public record Movement(int Id, int ItemId, int WarehouseId, decimal Quantity, string Type, string Reference, string Actor, DateTime Time);
public record Event(int Id, string Action, string Reference, string Actor, DateTime Time);
public class InventoryData
{
    public List<Item> Items { get; set; } = [];
    public List<Warehouse> Warehouses { get; set; } = [];
    public List<Supplier> Suppliers { get; set; } = [];
    public List<Requisition> Requisitions { get; set; } = [];
    public List<Order> Orders { get; set; } = [];
    public List<Movement> Movements { get; set; } = [];
    public List<Event> Events { get; set; } = [];
    public decimal Unallocated(Requisition r) => r.Quantity-Orders.Where(o => o.RequisitionId == r.Id).Sum(o => o.Quantity);
    public decimal Balance(int item, int warehouse) => Movements.Where(m => m.ItemId == item && m.WarehouseId == warehouse).Sum(m => m.Quantity);
}
