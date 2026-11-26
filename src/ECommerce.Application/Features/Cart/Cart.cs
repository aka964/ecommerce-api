using ECommerce.Application.Abstractions;
using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Cart;

public sealed record GetMyCartQuery : IQuery<Result<CartDto>>;

public sealed class GetMyCartHandler(ICartReader reader, ICurrentUser currentUser) : IQueryHandler<GetMyCartQuery, Result<CartDto>>
{
    public async ValueTask<Result<CartDto>> Handle(GetMyCartQuery query, CancellationToken cancellationToken) =>
        Result<CartDto>.Success(await reader.GetCartAsync(currentUser.RequiredId, cancellationToken));
}

public sealed record AddCartItemCommand(Guid ProductId, Guid VariantId, int Quantity) : ICommand<Result>;

public sealed class AddCartItemValidator : AbstractValidator<AddCartItemCommand>
{
    public AddCartItemValidator() => RuleFor(x => x.Quantity).InclusiveBetween(1, Domain.Carts.Cart.MaxQuantityPerLine);
}

public sealed class AddCartItemHandler(
    ICartRepository carts,
    IProductRepository products,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<AddCartItemCommand, Result>
{
    public async ValueTask<Result> Handle(AddCartItemCommand command, CancellationToken cancellationToken)
    {
        var productId = new ProductId(command.ProductId);
        var variantId = new VariantId(command.VariantId);

        // Check the item exists and is on sale now; stock is checked again, and reserved, at checkout.
        var product = await products.GetByIdAsync(productId, cancellationToken);
        if (product is null || product.Status is not ProductStatus.Published)
            return CatalogErrors.ProductNotFound;
        if (product.FindVariant(variantId) is null)
            return CatalogErrors.VariantNotFound;

        var now = clock.GetUtcNow();
        var cart = await carts.GetForCustomerAsync(currentUser.RequiredId, cancellationToken);
        if (cart is null)
        {
            cart = Domain.Carts.Cart.CreateFor(currentUser.RequiredId, now);
            carts.Add(cart);
        }

        var added = cart.AddItem(productId, variantId, command.Quantity, now);
        if (added.IsFailure)
            return added;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ChangeCartItemQuantityCommand(Guid VariantId, int Quantity) : ICommand<Result>;

public sealed class ChangeCartItemQuantityValidator : AbstractValidator<ChangeCartItemQuantityCommand>
{
    public ChangeCartItemQuantityValidator() => RuleFor(x => x.Quantity).InclusiveBetween(0, Domain.Carts.Cart.MaxQuantityPerLine);
}

public sealed class ChangeCartItemQuantityHandler(ICartRepository carts, ICurrentUser currentUser, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ChangeCartItemQuantityCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeCartItemQuantityCommand command, CancellationToken cancellationToken)
    {
        var cart = await carts.GetForCustomerAsync(currentUser.RequiredId, cancellationToken);
        if (cart is null)
            return CartErrors.ItemNotFound;

        var changed = cart.ChangeQuantity(new VariantId(command.VariantId), command.Quantity, clock.GetUtcNow());
        if (changed.IsFailure)
            return changed;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RemoveCartItemCommand(Guid VariantId) : ICommand<Result>;

public sealed class RemoveCartItemHandler(ICartRepository carts, ICurrentUser currentUser, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RemoveCartItemCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveCartItemCommand command, CancellationToken cancellationToken)
    {
        var cart = await carts.GetForCustomerAsync(currentUser.RequiredId, cancellationToken);
        if (cart is null)
            return CartErrors.ItemNotFound;

        var removed = cart.RemoveItem(new VariantId(command.VariantId), clock.GetUtcNow());
        if (removed.IsFailure)
            return removed;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
