using InventoryProcurement.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace InventoryProcurement.Data;

public class ErpDb(DbContextOptions<ErpDb> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Requisition> Requisitions => Set<Requisition>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<Event> Events => Set<Event>();

    protected override void ConfigureConventions(ModelConfigurationBuilder config) =>
        config.Properties<decimal>().HavePrecision(18, 4);

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Item>(e => { e.HasIndex(x => x.Code).IsUnique(); Text(e, "Code", "Name", "Unit"); });
        b.Entity<Warehouse>(e => { e.HasIndex(x => x.Code).IsUnique(); Text(e, "Code", "Name"); });
        b.Entity<Supplier>(e => Text(e, "Name", "Contact"));
        b.Entity<Requisition>(e =>
        {
            Text(e, "Reason", "DecisionReason", "Requester");
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Order>(e =>
        {
            e.Property(x => x.Currency).HasMaxLength(3);
            e.HasOne<Requisition>().WithMany().HasForeignKey(x => x.RequisitionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Orders_Received", "[Received] >= 0 AND [Received] <= [Quantity]"));
        });
        b.Entity<Movement>(e =>
        {
            Text(e, "Reference", "Actor");
            e.Property(x => x.Type).HasMaxLength(20);
            e.HasIndex(x => new { x.ItemId, x.WarehouseId });
            e.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Event>(e => Text(e, "Action", "Reference", "Actor"));
    }

    private static void Text(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder e, params string[] names)
    {
        foreach (var name in names) e.Property(name).HasMaxLength(256);
    }
}
