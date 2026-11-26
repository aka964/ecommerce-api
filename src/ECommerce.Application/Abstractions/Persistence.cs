using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;

namespace ECommerce.Application.Abstractions;

/// <summary>
/// Commits tracked changes and, in the same transaction, the domain events raised by the
/// aggregates (transactional outbox). Events are delivered after the commit, never before.
/// </summary>
public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">Another request changed the same data first.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Optimistic concurrency failure, e.g. two checkouts reserving the last unit at once.</summary>
public sealed class ConcurrencyConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public interface IUserRepository
{
    Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken);
    Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken);
    Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken);
    Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken);
    void Add(User user);
}

public interface IBrandRepository
{
    Task<Brand?> GetByIdAsync(BrandId id, CancellationToken cancellationToken);
    Task<bool> NameExistsAsync(string name, BrandId? except, CancellationToken cancellationToken);
    Task<bool> HasProductsAsync(BrandId id, CancellationToken cancellationToken);
    void Add(Brand brand);
    void Remove(Brand brand);
}

public interface ICategoryRepository
{
    Task<Category?> GetByIdAsync(CategoryId id, CancellationToken cancellationToken);
    Task<bool> NameExistsAsync(string name, CategoryId? except, CancellationToken cancellationToken);
    Task<bool> HasProductsAsync(CategoryId id, CancellationToken cancellationToken);
    void Add(Category category);
    void Remove(Category category);
}

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<ProductId> ids, CancellationToken cancellationToken);
    Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken);
    void Add(Product product);
}

public interface ICartRepository
{
    Task<Cart?> GetForCustomerAsync(UserId customerId, CancellationToken cancellationToken);
    void Add(Cart cart);
}

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken);
    void Add(Order order);
}
