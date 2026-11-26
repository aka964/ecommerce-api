using ECommerce.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.OrderNumber).HasMaxLength(30);
        builder.HasIndex(o => o.OrderNumber).IsUnique();
        builder.HasIndex(o => new { o.CustomerId, o.PlacedAt });
        builder.HasIndex(o => o.Status);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentReference).HasMaxLength(200);
        builder.Property(o => o.Carrier).HasMaxLength(100);
        builder.Property(o => o.TrackingNumber).HasMaxLength(100);
        builder.Property(o => o.CancellationReason).HasMaxLength(Order.ReasonMaxLength);

        builder.ComplexProperty(o => o.Total, total =>
        {
            total.Property(m => m.Amount).HasColumnName("total_amount");
            total.Property(m => m.Currency).HasColumnName("total_currency").HasMaxLength(3);
        });

        builder.ComplexProperty(o => o.ShippingAddress, address =>
        {
            address.Property(a => a.RecipientName).HasColumnName("ship_recipient_name").HasMaxLength(100);
            address.Property(a => a.Phone).HasColumnName("ship_phone").HasMaxLength(30);
            address.Property(a => a.Street).HasColumnName("ship_street").HasMaxLength(200);
            address.Property(a => a.City).HasColumnName("ship_city").HasMaxLength(100);
            address.Property(a => a.State).HasColumnName("ship_state").HasMaxLength(100);
            address.Property(a => a.Country).HasColumnName("ship_country").HasMaxLength(100);
            address.Property(a => a.PostalCode).HasColumnName("ship_postal_code").HasMaxLength(20);
        });

        builder.OwnsMany(o => o.Lines, line =>
        {
            line.ToTable("order_lines");
            line.WithOwner().HasForeignKey("OrderId");
            line.Property<int>("Id");
            line.HasKey("Id");
            line.Property(l => l.ProductName).HasMaxLength(200);
            line.Property(l => l.Sku).HasMaxLength(64);
            line.Property(l => l.Size).HasMaxLength(30);
            line.Property(l => l.Color).HasMaxLength(30);
            line.OwnsOne(l => l.UnitPrice, price =>
            {
                price.Property(m => m.Amount).HasColumnName("unit_price_amount");
                price.Property(m => m.Currency).HasColumnName("unit_price_currency").HasMaxLength(3);
            });
            line.Ignore(l => l.LineTotal);
        });
        builder.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(o => o.DomainEvents);
    }
}
