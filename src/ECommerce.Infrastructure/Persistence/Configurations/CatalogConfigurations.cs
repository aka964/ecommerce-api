using ECommerce.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations;

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        // citext: "Nike" and "nike" are the same brand, for lookups and for the unique index.
        builder.Property(b => b.Name).HasColumnType("citext").HasMaxLength(Brand.NameMaxLength);
        builder.HasIndex(b => b.Name).IsUnique();
        builder.Ignore(b => b.DomainEvents);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasColumnType("citext").HasMaxLength(Category.NameMaxLength);
        builder.HasIndex(c => c.Name).IsUnique();
        builder.Ignore(c => c.DomainEvents);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(Product.NameMaxLength);
        builder.Property(p => p.Description).HasMaxLength(Product.DescriptionMaxLength);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);

        builder.ComplexProperty(p => p.Price, price =>
        {
            price.Property(m => m.Amount).HasColumnName("price_amount");
            price.Property(m => m.Currency).HasColumnName("price_currency").HasMaxLength(3);
        });

        // PostgreSQL's xmin system column: a concurrent stock change makes SaveChanges fail
        // instead of silently overwriting the other request's reservation.
        builder.Property(p => p.Version).IsRowVersion();

        builder.HasOne<Brand>().WithMany().HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

        builder.PrimitiveCollection<List<string>>("_images").HasColumnName("images");
        builder.Ignore(p => p.Images);

        builder.HasMany(p => p.Variants).WithOne().HasForeignKey("ProductId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Variants).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(p => p.UnitPrice);
        builder.Ignore(p => p.DomainEvents);
        builder.HasIndex(p => p.Status);
    }
}

internal sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Sku).HasMaxLength(ProductVariant.SkuMaxLength);
        builder.Property(v => v.Size).HasMaxLength(ProductVariant.OptionMaxLength);
        builder.Property(v => v.Color).HasMaxLength(ProductVariant.OptionMaxLength);
        builder.HasIndex(v => v.Sku).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_product_variants_stock_not_negative", "stock_on_hand >= 0"));
    }
}
