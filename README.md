# ERP Inventory & Procurement

ASP.NET Core MVC application using C# and .NET 10. The application stores data in a local JSON file and runs without a database server or third-party NuGet packages.

## Run

Install the .NET 10 SDK, then from this folder run

```powershell
dotnet run --project ERP/InventoryProcurement.csproj --no-launch-profile --urls http://localhost:5080
```

Open http://localhost:5080. Use **Load sample data** on an empty workspace, or add your own items, warehouses and suppliers.

## Workflow

1. Submit a requisition for an item.
2. Approve or reject the pending request.
3. Create a purchase order from the approved quantity.
4. Receive all or part of the order into a warehouse.
5. Issue, transfer or adjust stock using the Operations forms.
6. Review stock, low-stock indicators, orders and movement history on the dashboard.

## Verification

```powershell
dotnet build ERP/InventoryProcurement.csproj
dotnet run --project Tests/Tests.csproj
```

## Data and design

The file is created at ERP/Data/inventory.json on the first change when running with the project content root. Back it up while the application is stopped. The store serializes changes within one application process and replaces the file after successful validation. Run only one instance against a given file. If the file is damaged or in use, the application shows an explanation and leaves the file unchanged. Git ignores ERP/Data, so the data is not backed up with the code.

The domain records live in ERP/Models, transaction rules in ERP/Services, MVC actions in ERP/Controllers and the dashboard in ERP/Views. Tests exercise the transaction service using temporary files.

## Current scope

This is a local working MVP. Requisitions and purchase orders each contain one item. An approved requisition can be split across multiple orders. Stock availability equals on-hand stock because reservations are outside this version. Adjustments record the entered actor and reason directly. Actor names are entered manually and do not establish identity or permissions. Master records can be created and items and suppliers activated or deactivated.

The application has no multi-user identity enforcement, production database, approval threshold routing, draft requisition workflow, returns, reversal workflow, accounting integration or automated backups. These require further design before deployment to a shared production environment. The JSON store is intended for local use and small demonstrations. The original requirements propose a relational database for a later implementation.

## Business decisions

Confirm approval thresholds and separation of duties, currency and costing policies, unit conversions, retention, and whether stock reservations and returns are required. The low-stock indicator uses a strict less-than comparison.
