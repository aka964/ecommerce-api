using ECommerce.Application.Abstractions;
using ECommerce.Application.Behaviors;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Orders;

public sealed record SearchOrdersQuery(OrderStatus? Status, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<OrderSummaryDto>>>, IAdminOnly;

public sealed class SearchOrdersValidator : AbstractValidator<SearchOrdersQuery>
{
    public SearchOrdersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
    }
}

public sealed class SearchOrdersHandler(IOrderReader reader) : IQueryHandler<SearchOrdersQuery, Result<PagedResult<OrderSummaryDto>>>
{
    public async ValueTask<Result<PagedResult<OrderSummaryDto>>> Handle(SearchOrdersQuery query, CancellationToken cancellationToken) =>
        Result<PagedResult<OrderSummaryDto>>.Success(await reader.SearchAsync(
            new OrderSearch(CustomerId: null, query.Status, query.Page, query.PageSize), cancellationToken));
}

public sealed record ShipOrderCommand(Guid OrderId, string Carrier, string TrackingNumber) : ICommand<Result>, IAdminOnly;

public sealed class ShipOrderValidator : AbstractValidator<ShipOrderCommand>
{
    public ShipOrderValidator()
    {
        RuleFor(x => x.Carrier).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TrackingNumber).NotEmpty().MaximumLength(100);
    }
}

public sealed class ShipOrderHandler(IOrderRepository orders, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ShipOrderCommand, Result>
{
    public async ValueTask<Result> Handle(ShipOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null)
            return OrderErrors.NotFound;

        var shipped = order.Ship(command.Carrier, command.TrackingNumber, clock.GetUtcNow());
        if (shipped.IsFailure)
            return shipped;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record MarkOrderDeliveredCommand(Guid OrderId) : ICommand<Result>, IAdminOnly;

public sealed class MarkOrderDeliveredHandler(IOrderRepository orders, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<MarkOrderDeliveredCommand, Result>
{
    public async ValueTask<Result> Handle(MarkOrderDeliveredCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null)
            return OrderErrors.NotFound;

        var delivered = order.MarkDelivered(clock.GetUtcNow());
        if (delivered.IsFailure)
            return delivered;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record CancelOrderCommand(Guid OrderId, string Reason) : ICommand<Result>, IAdminOnly;

public sealed class CancelOrderValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(Order.ReasonMaxLength);
}

public sealed class CancelOrderHandler(IOrderRepository orders, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CancelOrderCommand, Result>
{
    public async ValueTask<Result> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null)
            return OrderErrors.NotFound;

        var cancelled = order.Cancel(command.Reason, clock.GetUtcNow());
        if (cancelled.IsFailure)
            return cancelled;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
