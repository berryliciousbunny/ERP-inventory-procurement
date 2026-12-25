using System.Net;
using System.Text.RegularExpressions;
using InventoryProcurement.Data;
using InventoryProcurement.Models;
using InventoryProcurement.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

static class TestProgram
{
    const string Password = "Test-Passw0rd";
    static int count;

    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FAILED: " + name);
        Console.WriteLine("PASS " + name); count++;
    }

    static async Task Reject(Func<Task> action, string name)
    {
        try { await action(); } catch (ArgumentException) { Check(true, name); return; }
        throw new Exception("Expected rejection: " + name);
    }

    static async Task Main()
    {
        var server = Environment.GetEnvironmentVariable("ERP_TEST_CONNECTION")
            ?? throw new Exception("Set ERP_TEST_CONNECTION to a SQL Server connection string, or run: docker compose run --rm --build tests");
        // Each run uses its own databases and deletes them afterwards.
        string Database() => new SqlConnectionStringBuilder(server) { InitialCatalog = "ErpTest_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "ERP", "InventoryProcurement.csproj"))) root = root.Parent ?? throw new Exception("ERP folder not found.");
        Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_INVENTORYPROCUREMENT", Path.Combine(root.FullName, "ERP"));
        await StoreTests(Database());
        await WebTests(Database());
        Console.WriteLine(count + " checks passed.");
    }

    static async Task StoreTests(string connection)
    {
        ErpDb Open() => new(new DbContextOptionsBuilder<ErpDb>().UseSqlServer(connection).Options);
        await using var db = Open();
        try
        {
            await db.Database.MigrateAsync();
            Actor requester = new("u1", "requester"), manager = new("u2", "manager"), worker = new("u3", "worker");
            foreach (var a in new[] { requester, manager, worker }) db.Users.Add(new AppUser { Id = a.Id, UserName = a.Name });
            await db.SaveChangesAsync();
            var store = new InventoryStore(db);
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            await store.Seed(manager);
            var d = await store.Snapshot();
            int item = d.Items.Single(x => x.Code == "ITM-001").Id, main = d.Warehouses.Single(x => x.Code == "MAIN").Id, aux = d.Warehouses.Single(x => x.Code == "AUX").Id, supplier = d.Suppliers[0].Id;
            async Task<decimal> Balance(int wh) => (await store.Snapshot()).Balance(item, wh);

            Check(await Balance(main) == 25, "Opening balance");
            await Reject(() => store.AddItem("itm-001", "Duplicate", "box", 0, manager), "Duplicate item");
            await Reject(() => store.Request(item, 1, DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"), "Late", requester), "Past needed date rejected");
            await store.Request(item, 12, today, "Replenishment", requester);
            int req = (await store.Snapshot()).Requisitions[0].Id;
            await Reject(() => store.Decide(req, true, "", requester), "Own request cannot be approved");
            await Reject(() => store.Decide(req, false, "", manager), "Rejection needs a reason");
            await store.Decide(req, true, "", manager);
            await Reject(() => store.Decide(req, true, "", manager), "Repeat decision rejected");
            await store.CreateOrder(req, supplier, 10, 2.5m, "USD", manager);
            int po = (await store.Snapshot()).Orders[0].Id;
            await Reject(() => store.CreateOrder(req, supplier, 3, 2.5m, "USD", manager), "Over-allocation rejected");
            await store.Receive(po, main, 4, worker);
            Check(await Balance(main) == 29 && (await store.Snapshot()).Orders[0].Received == 4, "Partial receipt");
            await Reject(() => store.Receive(po, main, 7, worker), "Over-receipt rejected");
            Check(await Balance(main) == 29, "Rejected receipt leaves stock unchanged");
            await store.Transfer(item, main, aux, 5, "TR-1", worker);
            Check(await Balance(main) == 24 && await Balance(aux) == 5, "Transfer balances");
            await Reject(() => store.Transfer(item, aux, main, 6, "TR-2", worker), "Insufficient transfer rejected");
            await store.Issue(item, aux, 2, "ISS-1", worker);
            await Reject(() => store.Issue(item, aux, 4, "ISS-2", worker), "Negative stock prevented");
            await store.Adjust(item, aux, -1, "Count correction", manager);
            Check(await Balance(aux) == 2, "Signed adjustment");
            await store.Receive(po, main, 6, worker);
            Check((await store.Snapshot()).Orders[0].Received == 10, "Order fully received");

            await store.Request(item, 3, today, "Last order", requester);
            int last = (await store.Snapshot()).Requisitions[0].Id;
            await store.Decide(last, true, "", manager);
            d = await store.Snapshot();
            Check(d.Unallocated(d.Requisitions[1]) == 2 && d.Unallocated(d.Requisitions[0]) == 3, "Unallocated quantity");
            await store.CreateOrder(last, supplier, 3, 2.5m, "USD", manager);
            d = await store.Snapshot();
            Check(Forms.For(Roles.Employer, d, []).Single(f => f.Operation == "order").Fields[0].Options!.Single().Value == req.ToString(), "Fully ordered request not offered");
            await store.SetItemActive(item, false, manager);
            var before = await Balance(main);
            await store.Receive(d.Orders[0].Id, main, 3, worker);
            Check(await Balance(main) == before + 3, "Receipt after item deactivated");
            await Reject(() => store.Issue(item, main, 1, "ISS-3", worker), "Issue of inactive item rejected");
            await store.SetItemActive(item, true, manager);

            // Stock is 2 in AUX. Of ten simultaneous issues of 1, exactly two may succeed.
            var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async n =>
            {
                await using var own = Open();
                try { await new InventoryStore(own).Issue(item, aux, 1, "RACE-" + n, worker); return true; }
                catch (ArgumentException) { return false; }
            }));
            Check(results.Count(x => x) == 2 && await Balance(aux) == 0, "Simultaneous issues cannot overdraw stock");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    static async Task WebTests(string connection)
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Erp", connection);
            foreach (var role in Roles.All) b.UseSetting($"Seed:{role}Password", Password);
            b.UseSetting("Seed:SampleData", "true");
        });
        try
        {
            var anonymous = new Browser(app);
            foreach (var role in Roles.All)
                Check((await anonymous.Get("/" + role)).Path == "/Account/Login", role + " panel needs a login");
            Check(!await anonymous.Login("admin", "Wrong-Passw0rd"), "Wrong password rejected");

            var admin = new Browser(app); var employer = new Browser(app); var employee = new Browser(app);
            Browser[] all = [admin, employer, employee];
            foreach (var (browser, role) in all.Zip(Roles.All))
            {
                Check(await browser.Login(role.ToLowerInvariant(), Password) && browser.Path == "/" + role, role + " login opens the " + role + " panel");
                foreach (var other in Roles.All.Where(r => r != role))
                    Check((await browser.Get("/" + other)).Status == HttpStatusCode.Forbidden, role + " cannot open the " + other + " panel");
            }

            // Every page opens for its own role only, and every link on it is styled as a button, menu item or tile.
            foreach (var (browser, role) in all.Zip(Roles.All))
            {
                var paths = Pages.For(role).Select(p => $"/{role}/{p.Action}").Concat(Forms.Menu(role).Select(f => "/Operations/Form?operation=" + f.Operation)).ToList();
                foreach (var path in paths)
                {
                    await browser.Get(path);
                    Check(browser.Status == HttpStatusCode.OK && !Regex.IsMatch(browser.Html, "<a (?![^>]*class=)"), role + " opens " + path);
                }
                foreach (var other in all.Where(b => b != browser))
                    foreach (var path in paths.Where(p => !p.EndsWith("=supplier") && !p.EndsWith("=supplier-active")))
                        if ((await other.Get(path)).Status != HttpStatusCode.Forbidden) throw new Exception("FAILED: another role can open " + path);
                Check(true, "Other roles cannot open the pages of " + role);
            }

            string[] operations = ["item", "item-active", "warehouse", "supplier", "supplier-active", "seed", "user-add", "user-role", "user-active", "user-password", "decide", "order", "adjust", "request", "receive", "issue", "transfer"];
            foreach (var (browser, role) in all.Zip(Roles.All))
                foreach (var op in operations.Where(o => !Forms.IsAllowed(role, o)))
                    Check((await browser.Post("/Operations/Execute", ("operation", op))).Status == HttpStatusCode.Forbidden, role + " cannot run " + op);
            Check((await employee.PostWithoutToken("/Operations/Execute", ("operation", "request"))) == HttpStatusCode.BadRequest, "Post without forgery token rejected");

            // The whole purchase flow through the three panels.
            await admin.Submit("item", "Item added by admin", ("code", "NEW-1"), ("name", "Stapler"), ("unit", "each"), ("reorder", "2"));
            await employee.Submit("request", "Employee submits a request", ("item", await employee.Option("request", "item", "NEW-1")), ("qty", "5"), ("date", DateTime.Today.ToString("yyyy-MM-dd")), ("reason", "Other"), ("note", "Desk <b>supplies</b>"));
            Check((await employer.Get("/Employer/Requests")).Html.Contains("Desk &lt;b&gt;supplies"), "Request text is encoded on the employer panel");
            await employer.Submit("decide", "Employer approves it", ("id", await employer.Option("decide", "id", "NEW-1")), ("decision", "approve"), ("reason", ""), ("note", ""));
            await employer.Submit("order", "Employer orders it", ("id", await employer.Option("order", "id", "NEW-1")), ("supplier", await employer.Option("order", "supplier", "Example")), ("qty", "5"), ("price", "9.75"), ("currency", "usd"));
            await employee.Get("/Employee/Deliveries");
            Check(employee.Html.Contains("NEW-1") && !employee.Html.Contains("9.75"), "Prices are not shown to employees");
            await employee.Submit("receive", "Employee receives it", ("id", await employee.Option("receive", "id", "NEW-1")), ("wh", await employee.Option("receive", "wh", "MAIN")), ("qty", "5"));
            await employee.Get("/Employee/Stock");
            Check(Regex.IsMatch(employee.Html, "NEW-1</small></td><td>MAIN</td><td class=\"num\">5 each"), "Received stock is shown");
            async Task Adjust(string direction, string note)
            {
                var fields = new[] { ("operation", "adjust"), ("item", await employer.Option("adjust", "item", "NEW-1")), ("wh", await employer.Option("adjust", "wh", "MAIN")), ("direction", direction), ("qty", "2"), ("reason", "Other"), ("note", note) };
                await employer.Post("/Operations/Execute", fields);
            }
            await Adjust("remove", "");
            Check(employer.Html.Contains("Add a note") && Regex.IsMatch(employer.Html, "name=\"qty\"[^>]*value=\"2\""), "Rejected form keeps what was entered");
            await Adjust("remove", "Broken");
            Check(employer.Path == "/Employer/Stock" && Regex.IsMatch(employer.Html, "NEW-1</small></td><td>MAIN</td><td class=\"num\">3 each"), "Employer removes stock");
            Check((await employer.Get("/Employer/History")).Html.Contains("Other: Broken"), "Reason and note are kept in the history");

            async Task Users(string name, params (string, string)[] fields) { await admin.Post("/Operations/Execute", fields); Check(admin.Html.Contains("Saved:") && admin.Path == "/Admin/Accounts", name); }
            await Users("Admin adds an account", ("operation", "user-add"), ("username", "sam"), ("role", Roles.Employee), ("password", Password));
            var sam = new Browser(app);
            Check(await sam.Login("sam", Password) && sam.Path == "/Employee", "New account can log in");
            Check(!(await sam.Get("/Employee/Requests")).Html.Contains("Desk &lt;b&gt;supplies"), "Employees see only their own requests");
            var samId = await admin.Option("user-active", "id", "sam");
            await Users("Admin changes a role", ("operation", "user-role"), ("id", samId), ("role", Roles.Employer));
            Check((await sam.Get("/Employee")).Path == "/Account/Login", "Role change ends the old session");
            Check(await sam.Login("sam", Password) && sam.Path == "/Employer", "New role applies at next login");
            await Users("Admin disables an account", ("operation", "user-active"), ("id", samId), ("active", "false"));
            Check((await sam.Get("/Employer")).Path == "/Account/Login", "Disabling ends the session");
            Check(!await sam.Login("sam", Password), "Disabled account cannot log in");
            await admin.Post("/Operations/Execute", ("operation", "user-active"), ("id", await admin.Option("user-active", "id", "admin")), ("active", "false"));
            Check(admin.Html.Contains("cannot change your own account"), "Admin cannot disable itself");

            await employee.Get("/Account/Password");
            await employee.Post("/Account/Password", ("current", Password), ("password", "Changed-Passw0rd"), ("repeat", "Changed-Passw0rd"));
            Check(employee.Html.Contains("Password changed.") && !await new Browser(app).Login("employee", Password), "User changes own password");

            foreach (var (browser, role) in all.Zip(Roles.All))
            {
                await browser.Post("/Account/Logout");
                Check(browser.Html.Contains("You have been logged out.") && (await browser.Get("/" + role)).Path == "/Account/Login", role + " logout ends the session");
            }
            for (int i = 0; i < 5; i++) await anonymous.Login("employer", "Wrong-Passw0rd");
            Check(!await anonymous.Login("employer", Password), "Repeated wrong passwords lock the account");
            Check((await anonymous.Get("/healthz")).Status == HttpStatusCode.OK, "Health check");
        }
        finally
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ErpDb>().Database.EnsureDeletedAsync();
        }
    }

    /// <summary>Follows redirects, keeps cookies and sends the forgery token from the last page, as a browser would.</summary>
    class Browser(WebApplicationFactory<Program> app)
    {
        private readonly HttpClient client = app.CreateClient();
        private string token = "";
        public string Html { get; private set; } = "";
        public string Path { get; private set; } = "";
        public HttpStatusCode Status { get; private set; }

        private async Task<Browser> Read(HttpResponseMessage response)
        {
            Html = await response.Content.ReadAsStringAsync();
            Html = Html.Replace("&#xB7;", "·");
            Path = response.RequestMessage!.RequestUri!.AbsolutePath; Status = response.StatusCode;
            var match = Regex.Match(Html, "__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)");
            if (match.Success) token = match.Groups[1].Value;
            return this;
        }

        public async Task<Browser> Get(string path) => await Read(await client.GetAsync(path));
        public async Task<Browser> Post(string path, params (string Key, string Value)[] fields) =>
            await Read(await client.PostAsync(path, Content([.. fields, ("__RequestVerificationToken", token)])));
        public async Task<HttpStatusCode> PostWithoutToken(string path, params (string Key, string Value)[] fields) =>
            (await client.PostAsync(path, Content(fields))).StatusCode;
        private static FormUrlEncodedContent Content((string Key, string Value)[] fields) => new(fields.Select(f => KeyValuePair.Create(f.Key, f.Value)));

        public async Task<bool> Login(string name, string password)
        {
            await Get("/Account/Login");
            await Post("/Account/Login", ("username", name), ("password", password));
            return Path != "/Account/Login";
        }

        public async Task Submit(string operation, string name, params (string, string)[] fields)
        {
            await Post("/Operations/Execute", [("operation", operation), .. fields]);
            Check(Html.Contains("Saved:"), name);
        }

        /// <summary>Finds the value of a choice in the form for an operation.</summary>
        public async Task<string> Option(string operation, string field, string label)
        {
            await Get("/Operations/Form?operation=" + operation);
            var select = Html[Html.IndexOf($"<select id=\"f-{field}\"")..];
            return Regex.Match(select[..select.IndexOf("</select>")], $"<option value=\"([^\"]+)\"[^>]*>[^<]*{label}").Groups[1].Value;
        }
    }
}
