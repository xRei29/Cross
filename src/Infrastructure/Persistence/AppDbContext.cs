using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OrderRow> Orders => Set<OrderRow>();
    public DbSet<OrderLineRow> OrderLines => Set<OrderLineRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var order = modelBuilder.Entity<OrderRow>();
        order.HasKey(o => o.Id);
        // NOCASE: id не залежать від регістру, як у сховищі в пам'яті (ORD-001 = ord-001)
        order.Property(o => o.Id).HasMaxLength(32).UseCollation("NOCASE");
        order.Property(o => o.CustomerId).IsRequired().HasMaxLength(50);
        // статус зберігаємо текстом (Draft/Confirmed/Cancelled): зручно читати в БД
        order.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        order.Property(o => o.CreatedAt).IsRequired();

        // 1:N, видалення замовлення каскадно видаляє його рядки
        order.HasMany(o => o.Lines).WithOne(l => l.Order)
            .HasForeignKey(l => l.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderLineRow>(l =>
        {
            l.HasKey(x => x.Id);
            l.Property(x => x.OrderId).IsRequired().HasMaxLength(32).UseCollation("NOCASE");
            l.Property(x => x.ProductId).IsRequired().HasMaxLength(50);
            l.Property(x => x.Name).IsRequired().HasMaxLength(200);
            l.Property(x => x.Price).IsRequired().HasPrecision(18, 2);
            l.Property(x => x.Quantity).IsRequired();
        });
    }
}
