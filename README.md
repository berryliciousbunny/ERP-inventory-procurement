# ERP Inventory & Procurement

ASP.NET Core MVC application using C#, .NET 10, Entity Framework Core and SQL Server. Each user logs in and works in the panel for their role.

## Run with Docker

You need Docker Desktop with about 2 GB of free memory for SQL Server.

1. Copy `.env.example` to `.env` and fill in the passwords. Git ignores `.env`.
2. From this folder run

```powershell
docker compose up -d --build --wait db app
```

3. Open http://localhost:5080 and log in as `admin`, `employer` or `employee` with the passwords from `.env`.

By starting the database container you accept the SQL Server license terms. The Developer edition is free for development and testing, not for production.

`docker compose stop` stops the application and keeps the data. `docker compose down -v` also deletes the database.

The passwords in `.env` only create accounts that do not exist yet. Editing them later does not change existing accounts, so use the Password page or the admin panel instead.

## Roles

| Role | Can do | Matches in the requirements |
| --- | --- | --- |
| Admin | Accounts and roles, items, warehouses, suppliers, activity log | Administrator |
| Employer | Approve or reject requests, create orders, adjust stock, maintain suppliers, view all stock and purchasing | Approver, buyer, inventory manager, finance viewer |
| Employee | Submit and follow own requests, receive, issue and transfer stock | Requester, warehouse operator |

Each section of a panel is its own page, such as `/Employer/Requests`. The New action menu opens the form for each operation. Forms offer fixed lists for units, currencies and reasons, with a note for anything else; the lists are in `Forms.cs`.

Each account has one role. The server checks the role on every page and every change. Nobody can decide their own request. Disabling an account, resetting its password or changing its role ends its open sessions. Five wrong passwords lock an account for 15 minutes.

## Workflow

1. An employee submits a requisition.
2. An employer approves or rejects it, then creates a purchase order from the approved quantity.
3. An employee receives all or part of the order into a warehouse, and issues or transfers stock.
4. An employer reviews stock and history, and adjusts stock after a count.

## Tests

```powershell
docker compose run --rm --build tests
```

The tests create temporary databases on the SQL Server container and delete them afterwards. They cover the stock and purchasing rules, simultaneous changes, login, logout and what each role can and cannot do.

## Run without Docker

Install the .NET 10 SDK and have a SQL Server available. Set `ConnectionStrings__Erp` to its connection string and `Seed__AdminPassword` for the first start, then run

```powershell
dotnet run --project ERP/InventoryProcurement.csproj
```

## Design

Records are in `ERP/Models`, along with the pages in each role's menu (`Pages.cs`) and the operations each role may run (`Forms.cs`). Transaction rules are in `ERP/Services`, the database and its migrations in `ERP/Data`, and one controller and view folder per panel. The application updates the database when it starts. Changes run one at a time inside a database transaction, so simultaneous changes cannot overdraw stock.

After changing a record, add a migration with `dotnet ef migrations add <Name> --project ERP -o Data/Migrations`.

## Current scope

This is a working version for local use. Requisitions and purchase orders each contain one item. An approved requisition can be split across multiple orders. Panels show the latest 200 movements and activity entries.

Before shared or production use it still needs HTTPS, a licensed SQL Server edition, a database account with fewer rights than `sa`, and backups. Draft requisitions, orders with several items, approval thresholds, report filters, reservations, returns, reversals and accounting integration are not built.

## Business decisions

Confirm approval thresholds, currency and costing policies, unit conversions, retention, and whether stock reservations and returns are required. The low-stock indicator uses a strict less-than comparison.
