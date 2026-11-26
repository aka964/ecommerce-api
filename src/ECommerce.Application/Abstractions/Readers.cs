using ECommerce.Domain.Catalog;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;

namespace ECommerce.Application.Abstractions;

// Read side: queries project straight to DTOs with no tracking and no aggregates.
// Implemented in Infrastructure, so the Application layer stays free of EF Core.

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed record BrandDto(Guid Id, string Name);

public sealed record CategoryDto(Guid Id, string Name);

public sealed record ProductSummaryDto(
    Guid Id, string Name, string Brand, string Category, decimal Price, decimal UnitPrice, string Currency,
    int DiscountPercent, string? ImageUrl, bool InStock);

public sealed record VariantDto(Guid Id, string Sku, string Size, string Color, int StockOnHand);

public sealed record ProductDetailsDto(
    Guid Id, string Name, string Description, Guid BrandId, string Brand, Guid CategoryId, string Category,
    decimal Price, decimal UnitPrice, string Currency, int DiscountPercent, string Status,
    IReadOnlyList<string> Images, IReadOnlyList<VariantDto> Variants);

public sealed record ProductSearch(
    string? Text, Guid? BrandId, Guid? CategoryId, decimal? MinPrice, decimal? MaxPrice,
    bool IncludeUnpublished, int Page, int PageSize);

public interface ICatalogReader
{
    Task<IReadOnlyList<BrandDto>> ListBrandsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken);
    Task<PagedResult<ProductSummaryDto>> SearchProductsAsync(ProductSearch search, CancellationToken cancellationToken);
    Task<ProductDetailsDto?> GetProductAsync(ProductId id, bool includeUnpublished, CancellationToken cancellationToken);
}

public sealed record CartLineDto(
    Guid ProductId, Guid VariantId, string ProductName, string Sku, string Size, string Color,
    int Quantity, decimal UnitPrice, decimal LineTotal, bool Available);

public sealed record CartDto(IReadOnlyList<CartLineDto> Lines, decimal Total, string Currency);

public interface ICartReader
{
    Task<CartDto> GetCartAsync(UserId customerId, CancellationToken cancellationToken);
}

public sealed record OrderSummaryDto(Guid Id, string OrderNumber, string Status, decimal Total, string Currency, DateTimeOffset PlacedAt, int ItemCount);

public sealed record OrderLineDto(Guid ProductId, Guid VariantId, string ProductName, string Sku, string Size, string Color, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record ShippingAddressDto(string RecipientName, string Phone, string Street, string City, string? State, string Country, string? PostalCode);

public sealed record OrderDetailsDto(
    Guid Id, string OrderNumber, Guid CustomerId, string Status, decimal Total, string Currency,
    DateTimeOffset PlacedAt, DateTimeOffset? PaidAt, DateTimeOffset? ShippedAt, string? Carrier, string? TrackingNumber,
    DateTimeOffset? DeliveredAt, DateTimeOffset? CancelledAt, string? CancellationReason,
    ShippingAddressDto ShippingAddress, IReadOnlyList<OrderLineDto> Lines);

public sealed record OrderSearch(UserId? CustomerId, OrderStatus? Status, int Page, int PageSize);

public interface IOrderReader
{
    Task<PagedResult<OrderSummaryDto>> SearchAsync(OrderSearch search, CancellationToken cancellationToken);
    Task<OrderDetailsDto?> GetAsync(OrderId id, CancellationToken cancellationToken);
}

public sealed record AddressDto(Guid Id, string Label, string RecipientName, string Phone, string Street, string City, string? State, string Country, string? PostalCode);

public sealed record ProfileDto(Guid Id, string Email, string FirstName, string LastName, string Role, IReadOnlyList<AddressDto> Addresses);

public interface IAccountReader
{
    Task<ProfileDto?> GetProfileAsync(UserId id, CancellationToken cancellationToken);
}
