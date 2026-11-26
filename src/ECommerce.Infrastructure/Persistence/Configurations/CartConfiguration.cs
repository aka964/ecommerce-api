using ECommerce.Domain.Carts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations;

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => c.CustomerId).IsUnique();

        builder.OwnsMany(c => c.Items, item =>
        {
            item.ToTable("cart_items");
            item.WithOwner().HasForeignKey("CartId");
            item.Property<int>("Id");
            item.HasKey("Id");
        });
        builder.Navigation(c => c.Items).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.IsEmpty);
        builder.Ignore(c => c.DomainEvents);
    }
}
