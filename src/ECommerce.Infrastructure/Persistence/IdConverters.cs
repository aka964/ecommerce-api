using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ECommerce.Infrastructure.Persistence;

internal sealed class UserIdConverter() : ValueConverter<UserId, Guid>(id => id.Value, value => new UserId(value));
internal sealed class AddressIdConverter() : ValueConverter<AddressId, Guid>(id => id.Value, value => new AddressId(value));
internal sealed class BrandIdConverter() : ValueConverter<BrandId, Guid>(id => id.Value, value => new BrandId(value));
internal sealed class CategoryIdConverter() : ValueConverter<CategoryId, Guid>(id => id.Value, value => new CategoryId(value));
internal sealed class ProductIdConverter() : ValueConverter<ProductId, Guid>(id => id.Value, value => new ProductId(value));
internal sealed class VariantIdConverter() : ValueConverter<VariantId, Guid>(id => id.Value, value => new VariantId(value));
internal sealed class CartIdConverter() : ValueConverter<CartId, Guid>(id => id.Value, value => new CartId(value));
internal sealed class OrderIdConverter() : ValueConverter<OrderId, Guid>(id => id.Value, value => new OrderId(value));
