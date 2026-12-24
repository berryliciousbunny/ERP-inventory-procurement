using System.Globalization;
using InventoryProcurement.Services;
using InventoryProcurement.Models;
using Microsoft.AspNetCore.Mvc;
namespace InventoryProcurement.Controllers;
public record Choice(string Value,string Label);
public record Field(string Name,string Label,string Type="text",List<Choice>? Options=null,string? Default=null);
public record FormSpec(string Action,string Title,List<Field> Fields);
public record Dashboard(InventoryData Data,List<FormSpec> Forms);
public class HomeController(InventoryStore store,ILogger<HomeController> logger) : Controller
{
    private static List<FormSpec> Forms(InventoryData d)
    {
        List<Choice> Items()=>d.Items.Where(x=>x.Active).Select(x=>new Choice(x.Id.ToString(),x.Code+" · "+x.Name)).ToList();
        List<Choice> Wh()=>d.Warehouses.Select(x=>new Choice(x.Id.ToString(),x.Code+" · "+x.Name)).ToList();
        List<Choice> Suppliers()=>d.Suppliers.Where(x=>x.Active).Select(x=>new Choice(x.Id.ToString(),x.Name)).ToList();
        List<Choice> Reqs(string status)=>d.Requisitions.Where(x=>x.Status==status && d.Unallocated(x)>0).Select(x=>new Choice(x.Id.ToString(),"REQ-"+x.Id)).ToList();
        List<Choice> Orders()=>d.Orders.Where(x=>x.Received<x.Quantity).Select(x=>new Choice(x.Id.ToString(),"PO-"+x.Id)).ToList();
        Field Item()=>new("item","Item","select",Items());
        Field Warehouse(string name="wh",string label="Warehouse")=>new(name,label,"select",Wh());
        Field Qty()=>new("qty","Quantity","number");
        Field Actor()=>new("actor","Business actor name");
        return [
            new("item","Add item",[new("code","Code"),new("name","Name"),new("unit","Unit"),new("reorder","Reorder point","number",Default:"0")]),
            new("warehouse","Add warehouse",[new("code","Code"),new("name","Name")]),
            new("supplier","Add supplier",[new("name","Name"),new("contact","Contact")]),
            new("item-active","Change item status",[new("id","Item","select",d.Items.Select(x=>new Choice(x.Id.ToString(),x.Code+" · "+(x.Active?"Active":"Inactive"))).ToList()),new("active","Status","select",[new("true","Active"),new("false","Inactive")])]),
            new("supplier-active","Change supplier status",[new("id","Supplier","select",d.Suppliers.Select(x=>new Choice(x.Id.ToString(),x.Name+" · "+(x.Active?"Active":"Inactive"))).ToList()),new("active","Status","select",[new("true","Active"),new("false","Inactive")])]),
            new("request","Submit requisition",[Item(),Qty(),new("date","Needed date","date",Default:DateTime.Today.ToString("yyyy-MM-dd")),new("reason","Justification"),Actor()]),
            new("decide","Decide requisition",[new("id","Pending request","select",Reqs("Pending")),new("decision","Decision","select",[new("approve","Approve"),new("reject","Reject")]),new("reason","Reason (required for rejection)"),Actor()]),
            new("order","Create purchase order",[new("id","Approved request","select",Reqs("Approved")),new("supplier","Supplier","select",Suppliers()),Qty(),new("price","Unit price","number"),new("currency","Currency","text",Default:"USD"),Actor()]),
            new("receive","Receive goods",[new("id","Open order","select",Orders()),Warehouse(),Qty(),Actor()]),
            new("issue","Issue stock",[Item(),Warehouse(),Qty(),new("reference","Reference"),Actor()]),
            new("transfer","Transfer stock",[Item(),Warehouse("from","Source"),Warehouse("to","Destination"),Qty(),new("reference","Reference"),Actor()]),
            new("adjust","Post adjustment",[Item(),Warehouse(),new("qty","Signed difference","number"),new("reason","Approval reason"),Actor()])
        ];
    }
    public IActionResult Index()
    {
        try { var d=store.Snapshot(); return View(new Dashboard(d,Forms(d))); }
        catch(DataFileException e) { return DataError(e); }
    }
    private ViewResult DataError(DataFileException e)
    {
        logger.LogError(e,"Data file could not be read.");
        Response.StatusCode=StatusCodes.Status500InternalServerError;
        return View("DataError",e.Message);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Execute(string operation)
    {
        string S(string k)=>Request.Form[k].ToString();
        int I(string k)=>int.TryParse(S(k),out int v)?v:throw new ArgumentException("Select a valid "+k+".");
        decimal N(string k)=>decimal.TryParse(S(k),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal v)?v:throw new ArgumentException("Enter a valid "+k+".");
        try
        {
            switch(operation)
            {
                case "item": store.AddItem(S("code"),S("name"),S("unit"),N("reorder")); break;
                case "warehouse": store.AddWarehouse(S("code"),S("name")); break;
                case "supplier": store.AddSupplier(S("name"),S("contact")); break;
                case "item-active": store.SetItemActive(I("id"),S("active")=="true"); break;
                case "supplier-active": store.SetSupplierActive(I("id"),S("active")=="true"); break;
                case "request": store.Request(I("item"),N("qty"),S("date"),S("reason"),S("actor")); break;
                case "decide":
                    if(S("decision")!="approve" && S("decision")!="reject") throw new ArgumentException("Select a decision.");
                    store.Decide(I("id"),S("decision")=="approve",S("reason"),S("actor")); break;
                case "order": store.CreateOrder(I("id"),I("supplier"),N("qty"),N("price"),S("currency"),S("actor")); break;
                case "receive": store.Receive(I("id"),I("wh"),N("qty"),S("actor")); break;
                case "issue": store.Issue(I("item"),I("wh"),N("qty"),S("reference"),S("actor")); break;
                case "transfer": store.Transfer(I("item"),I("from"),I("to"),N("qty"),S("reference"),S("actor")); break;
                case "adjust": store.Adjust(I("item"),I("wh"),N("qty"),S("reason"),S("actor")); break;
                case "seed": store.Seed(); break;
                default: throw new ArgumentException("Unknown operation.");
            }
            TempData["Message"]="Change saved.";
        }
        catch(ArgumentException e) { TempData["Error"]=e.Message; }
        catch(DataFileException e) { return DataError(e); }
        return RedirectToAction(nameof(Index));
    }
}
