using ECommerce.Application.Abstractions;
using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.RefreshTokens.Any(t => t.TokenHash == tokenHash), cancellationToken);

    public Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class BrandRepository(AppDbContext db) : IBrandRepository
{
    public Task<Brand?> GetByIdAsync(BrandId id, CancellationToken cancellationToken) =>
        db.Brands.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string name, BrandId? except, CancellationToken cancellationToken) =>
        db.Brands.AnyAsync(b => b.Name.ToLower() == name.ToLower() && (except == null || b.Id != except), cancellationToken);

    public Task<bool> HasProductsAsync(BrandId id, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(p => p.BrandId == id, cancellationToken);

    public void Add(Brand brand) => db.Brands.Add(brand);

    public void Remove(Brand brand) => db.Brands.Remove(brand);
}

internal sealed class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public Task<Category?> GetByIdAsync(CategoryId id, CancellationToken cancellationToken) =>
        db.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string name, CategoryId? except, CancellationToken cancellationToken) =>
        db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && (except == null || c.Id != except), cancellationToken);

    public Task<bool> HasProductsAsync(CategoryId id, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(p => p.CategoryId == id, cancellationToken);

    public void Add(Category category) => db.Categories.Add(category);

    public void Remove(Category category) => db.Categories.Remove(category);
}

internal sealed class ProductRepository(AppDbContext db) : IProductRepository
{
    public Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken) =>
        db.Products.Include(p => p.Variants).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<ProductId> ids, CancellationToken cancellationToken) =>
        await db.Products.Include(p => p.Variants).Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);

    public Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken) =>
        db.Set<ProductVariant>().AnyAsync(v => v.Sku == sku, cancellationToken);

    public void Add(Product product) => db.Products.Add(product);
}

internal sealed class CartRepository(AppDbContext db) : ICartRepository
{
    public Task<Cart?> GetForCustomerAsync(UserId customerId, CancellationToken cancellationToken) =>
        db.Carts.FirstOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);

    public void Add(Cart cart) => db.Carts.Add(cart);
}

internal sealed class OrderRepository(AppDbContext db) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken) =>
        db.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void Add(Order order) => db.Orders.Add(order);
}
