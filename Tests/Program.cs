using InventoryProcurement.Services;
var dir=Path.Combine(Path.GetTempPath(),"erp-tests-"+Guid.NewGuid());
Directory.CreateDirectory(dir);
try
{
    var store=new InventoryStore(Path.Combine(dir,"data.json"));
    int count=0;
    void Check(bool ok,string name) { if(!ok) throw new Exception("FAILED: "+name); Console.WriteLine("PASS "+name); count++; }
    void Reject(Action action,string name)
    {
        try { action(); } catch(ArgumentException) { Check(true,name); return; }
        throw new Exception("Expected rejection: "+name);
    }
    store.Seed();
    Check(store.Snapshot().Balance(1,1)==25,"Opening balance");
    Reject(()=>store.AddItem("itm-001","Duplicate","box",0),"Duplicate item");
    store.Request(1,12,DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"),"Replenishment","Requester");
    store.Decide(1,true,"","Approver");
    Reject(()=>store.Decide(1,true,"","Approver"),"Repeat decision rejected");
    store.CreateOrder(1,1,10,2.5m,"USD","Buyer");
    Reject(()=>store.CreateOrder(1,1,3,2.5m,"USD","Buyer"),"Over-allocation rejected");
    store.Receive(1,1,4,"Receiver");
    Check(store.Snapshot().Balance(1,1)==29 && store.Snapshot().Orders[0].Received==4,"Partial receipt");
    Reject(()=>store.Receive(1,1,7,"Receiver"),"Over-receipt rejected");
    Check(store.Snapshot().Balance(1,1)==29,"Rejected receipt leaves stock unchanged");
    store.Transfer(1,1,2,5,"TR-1","Operator");
    Check(store.Snapshot().Balance(1,1)==24 && store.Snapshot().Balance(1,2)==5,"Transfer balances");
    Reject(()=>store.Transfer(1,2,1,6,"TR-2","Operator"),"Insufficient transfer rejected");
    store.Issue(1,2,2,"ISS-1","Operator");
    Reject(()=>store.Issue(1,2,4,"ISS-2","Operator"),"Negative stock prevented");
    store.Adjust(1,2,-1,"Count correction","Manager");
    Check(store.Snapshot().Balance(1,2)==2,"Signed adjustment");
    store.Receive(1,1,6,"Receiver");
    Check(store.Snapshot().Orders[0].Received==10,"Order fully received");
    store.Request(1,3,DateTime.Today.ToString("yyyy-MM-dd"),"Last order","Requester");
    store.Decide(2,true,"","Approver");
    Check(store.Snapshot().Unallocated(store.Snapshot().Requisitions[0])==2 && store.Snapshot().Unallocated(store.Snapshot().Requisitions[1])==3,"Unallocated quantity");
    store.CreateOrder(2,1,3,2.5m,"USD","Buyer");
    Check(store.Snapshot().Unallocated(store.Snapshot().Requisitions[1])==0,"Fully ordered request has nothing left");
    store.SetItemActive(1,false);
    decimal before=store.Snapshot().Balance(1,1);
    store.Receive(2,1,3,"Receiver");
    Check(store.Snapshot().Balance(1,1)==before+3,"Receipt after item deactivated");
    Reject(()=>store.Issue(1,1,1,"ISS-3","Operator"),"Issue of inactive item rejected");
    foreach(var bad in new[] { "{bad","","null","{\"Items\":null}","{\"Items\":[null]}" })
    {
        var file=Path.Combine(dir,"bad.json"); File.WriteAllText(file,bad);
        var broken=new InventoryStore(file); int failures=0;
        try { broken.Snapshot(); } catch(DataFileException) { failures++; }
        try { broken.AddWarehouse("W","W"); } catch(DataFileException) { failures++; }
        Check(failures==2 && File.ReadAllText(file)==bad,"Damaged file reported and kept: "+(bad==""?"(empty)":bad));
    }
    Check(new InventoryStore(Path.Combine(dir,"data.json")).Snapshot().Movements.Count>0,"Persistence round trip");
    Console.WriteLine(count+" checks passed.");
}
finally { Directory.Delete(dir,true); }
