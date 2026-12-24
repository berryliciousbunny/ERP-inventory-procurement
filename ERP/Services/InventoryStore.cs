using System.Text.Json;
using InventoryProcurement.Models;
namespace InventoryProcurement.Services;
public sealed class DataFileException(string message, Exception? inner=null) : Exception(message,inner);
public sealed class InventoryStore(string path)
{
    private readonly object gate = new();
    private readonly JsonSerializerOptions json = new() { WriteIndented = true };
    private InventoryData Load()
    {
        if(!File.Exists(path)) return new();
        InventoryData? d;
        try { d=JsonSerializer.Deserialize<InventoryData>(File.ReadAllText(path),json); }
        catch(JsonException e) { throw new DataFileException("The data file is damaged and cannot be read.",e); }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { throw new DataFileException("The data file cannot be opened. Another program may be using it.",e); }
        if(d is null || new System.Collections.IEnumerable?[] { d.Items,d.Warehouses,d.Suppliers,d.Requisitions,d.Orders,d.Movements,d.Events }.Any(rows=>rows is null || rows.Cast<object?>().Contains(null)))
            throw new DataFileException("The data file is damaged and cannot be read.");
        return d;
    }
    public InventoryData Snapshot() { lock(gate) return Load(); }
    private void Change(Action<InventoryData> action)
    {
        lock(gate)
        {
            var d=Load(); action(d);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(d,json));
            File.Move(path+".tmp",path,true);
        }
    }
    private static int Next<T>(IEnumerable<T> rows, Func<T,int> id) => rows.Select(id).DefaultIfEmpty(0).Max()+1;
    private static string Required(string? s,string label)
    {
        if(string.IsNullOrWhiteSpace(s) || s.Length>250) throw new ArgumentException(label+" is required and must be at most 250 characters.");
        return s.Trim();
    }
    private static decimal Positive(decimal q)
    {
        if(q<=0 || q>1000000000 || decimal.Round(q,4)!=q) throw new ArgumentException("Enter a positive value up to 1 billion with at most 4 decimal places.");
        return q;
    }
    private static void ItemFor(InventoryData d,int id) { if(!d.Items.Any(x=>x.Id==id && x.Active)) throw new ArgumentException("Active item not found."); }
    private static void WarehouseFor(InventoryData d,int id) { if(!d.Warehouses.Any(x=>x.Id==id)) throw new ArgumentException("Warehouse not found."); }
    private static void Log(InventoryData d,string action,string reference,string actor) => d.Events.Add(new(Next(d.Events,x=>x.Id),action,reference,Required(actor,"Actor"),DateTime.UtcNow));
    private static void Move(InventoryData d,int item,int wh,decimal q,string type,string reference,string actor) => d.Movements.Add(new(Next(d.Movements,x=>x.Id),item,wh,q,type,reference,Required(actor,"Actor"),DateTime.UtcNow));
    public void AddItem(string code,string name,string unit,decimal reorder) => Change(d=>{
        code=Required(code,"Code").ToUpperInvariant();
        if(d.Items.Any(x=>x.Code==code)) throw new ArgumentException("Duplicate item code.");
        if(reorder<0 || reorder>1000000000) throw new ArgumentException("Invalid reorder point.");
        d.Items.Add(new(Next(d.Items,x=>x.Id),code,Required(name,"Name"),Required(unit,"Unit"),reorder,true));
    });
    public void SetItemActive(int id,bool active) => Change(d=>{
        int i=d.Items.FindIndex(x=>x.Id==id); if(i<0) throw new ArgumentException("Item not found.");
        d.Items[i]=d.Items[i] with { Active=active };
    });
    public void AddWarehouse(string code,string name) => Change(d=>{
        code=Required(code,"Code").ToUpperInvariant();
        if(d.Warehouses.Any(x=>x.Code==code)) throw new ArgumentException("Duplicate warehouse code.");
        d.Warehouses.Add(new(Next(d.Warehouses,x=>x.Id),code,Required(name,"Name")));
    });
    public void AddSupplier(string name,string contact) => Change(d=>d.Suppliers.Add(new(Next(d.Suppliers,x=>x.Id),Required(name,"Name"),Required(contact,"Contact"),true)));
    public void SetSupplierActive(int id,bool active) => Change(d=>{
        int i=d.Suppliers.FindIndex(x=>x.Id==id); if(i<0) throw new ArgumentException("Supplier not found.");
        d.Suppliers[i]=d.Suppliers[i] with { Active=active };
    });
    public void Request(int item,decimal qty,string date,string reason,string actor) => Change(d=>{
        ItemFor(d,item); Positive(qty);
        if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",out var needed) || needed<DateOnly.FromDateTime(DateTime.Today)) throw new ArgumentException("Needed date must be today or later.");
        int id=Next(d.Requisitions,x=>x.Id);
        d.Requisitions.Add(new(id,item,qty,date,Required(reason,"Reason"),"Pending",null)); Log(d,"Submitted","REQ-"+id,actor);
    });
    public void Decide(int id,bool approve,string reason,string actor) => Change(d=>{
        int i=d.Requisitions.FindIndex(x=>x.Id==id);
        if(i<0 || d.Requisitions[i].Status!="Pending") throw new ArgumentException("Pending request not found.");
        if(!approve) reason=Required(reason,"Rejection reason");
        d.Requisitions[i]=d.Requisitions[i] with { Status=approve?"Approved":"Rejected", DecisionReason=reason };
        Log(d,approve?"Approved":"Rejected","REQ-"+id,actor);
    });
    public void CreateOrder(int req,int supplier,decimal qty,decimal price,string currency,string actor) => Change(d=>{
        var r=d.Requisitions.SingleOrDefault(x=>x.Id==req && x.Status=="Approved") ?? throw new ArgumentException("Approved request not found.");
        ItemFor(d,r.ItemId);
        if(!d.Suppliers.Any(x=>x.Id==supplier && x.Active)) throw new ArgumentException("Active supplier not found.");
        Positive(qty); Positive(price);
        if(qty>d.Unallocated(r)) throw new ArgumentException("Quantity exceeds unallocated approval.");
        currency=Required(currency,"Currency").ToUpperInvariant();
        if(currency.Length!=3 || !currency.All(c=>c>='A' && c<='Z')) throw new ArgumentException("Use a three-letter currency code.");
        int id=Next(d.Orders,x=>x.Id);
        d.Orders.Add(new(id,req,supplier,qty,price,currency,0)); Log(d,"Created","PO-"+id,actor);
    });
    public void Receive(int order,int wh,decimal qty,string actor) => Change(d=>{
        int i=d.Orders.FindIndex(x=>x.Id==order); if(i<0) throw new ArgumentException("Order not found.");
        var o=d.Orders[i]; var r=d.Requisitions.Single(x=>x.Id==o.RequisitionId);
        // Goods already on order can still arrive after the item is deactivated.
        WarehouseFor(d,wh); Positive(qty);
        if(qty>o.Quantity-o.Received) throw new ArgumentException("Receipt exceeds outstanding quantity.");
        d.Orders[i]=o with { Received=o.Received+qty };
        Move(d,r.ItemId,wh,qty,"Receipt","PO-"+order,actor); Log(d,"Received","PO-"+order,actor);
    });
    public void Issue(int item,int wh,decimal qty,string reference,string actor) => Change(d=>{
        ItemFor(d,item); WarehouseFor(d,wh); Positive(qty);
        if(d.Balance(item,wh)<qty) throw new ArgumentException("Insufficient stock.");
        reference=Required(reference,"Reference"); Move(d,item,wh,-qty,"Issue",reference,actor); Log(d,"Issued",reference,actor);
    });
    public void Transfer(int item,int from,int to,decimal qty,string reference,string actor) => Change(d=>{
        ItemFor(d,item); WarehouseFor(d,from); WarehouseFor(d,to); Positive(qty);
        if(from==to) throw new ArgumentException("Warehouses must differ.");
        if(d.Balance(item,from)<qty) throw new ArgumentException("Insufficient source stock.");
        reference=Required(reference,"Reference");
        Move(d,item,from,-qty,"Transfer out",reference,actor); Move(d,item,to,qty,"Transfer in",reference,actor); Log(d,"Transferred",reference,actor);
    });
    public void Adjust(int item,int wh,decimal difference,string reason,string actor) => Change(d=>{
        ItemFor(d,item); WarehouseFor(d,wh); Positive(Math.Abs(difference));
        if(d.Balance(item,wh)+difference<0) throw new ArgumentException("Adjustment would make stock negative.");
        reason=Required(reason,"Reason"); Move(d,item,wh,difference,"Adjustment",reason,actor); Log(d,"Adjusted",reason,actor);
    });
    public void Seed() => Change(d=>{
        if(d.Items.Count+d.Warehouses.Count+d.Suppliers.Count+d.Requisitions.Count+d.Orders.Count+d.Movements.Count>0) throw new ArgumentException("Sample data requires an empty store.");
        d.Items.Add(new(1,"ITM-001","Office paper","box",10,true)); d.Items.Add(new(2,"ITM-002","Packing tape","roll",15,true));
        d.Warehouses.Add(new(1,"MAIN","Main warehouse")); d.Warehouses.Add(new(2,"AUX","Annex"));
        d.Suppliers.Add(new(1,"Example Supplies","orders@example.test",true));
        Move(d,1,1,25,"Opening","DEMO","Demo"); Move(d,2,1,8,"Opening","DEMO","Demo"); Log(d,"Seeded","DEMO","Demo");
    });
}
