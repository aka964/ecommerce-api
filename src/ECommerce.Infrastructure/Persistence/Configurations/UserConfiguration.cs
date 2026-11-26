using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email)
            .HasConversion(email => email.Value, value => Email.Create(value).Value)
            .HasMaxLength(Email.MaxLength);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.FirstName).HasMaxLength(User.NameMaxLength);
        builder.Property(u => u.LastName).HasMaxLength(User.NameMaxLength);
        builder.Property(u => u.PasswordHash).HasMaxLength(200);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);

        builder.OwnsMany(u => u.RefreshTokens, token =>
        {
            token.ToTable("refresh_tokens");
            token.WithOwner().HasForeignKey("UserId");
            token.HasKey(t => t.Id);
            token.Property(t => t.Id).ValueGeneratedNever();
            token.Property(t => t.TokenHash).HasMaxLength(100);
            token.HasIndex(t => t.TokenHash).IsUnique();
        });
        builder.Navigation(u => u.RefreshTokens).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(u => u.Addresses, address =>
        {
            address.ToTable("addresses");
            address.WithOwner().HasForeignKey("UserId");
            address.HasKey(a => a.Id);
            address.Property(a => a.Id).ValueGeneratedNever();
            address.Property(a => a.Label).HasMaxLength(50);
            address.Property(a => a.RecipientName).HasMaxLength(100);
            address.Property(a => a.Phone).HasMaxLength(30);
            address.Property(a => a.Street).HasMaxLength(200);
            address.Property(a => a.City).HasMaxLength(100);
            address.Property(a => a.State).HasMaxLength(100);
            address.Property(a => a.Country).HasMaxLength(100);
            address.Property(a => a.PostalCode).HasMaxLength(20);
        });
        builder.Navigation(u => u.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(u => u.FullName);
        builder.Ignore(u => u.DomainEvents);
    }
}
