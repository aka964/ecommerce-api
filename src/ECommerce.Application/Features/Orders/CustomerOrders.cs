using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Orders;

public sealed record GetMyOrdersQuery(int Page = 1, int PageSize = 20) : IQuery<Result<PagedResult<OrderSummaryDto>>>;

public sealed class GetMyOrdersValidator : AbstractValidator<GetMyOrdersQuery>
{
    public GetMyOrdersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

public sealed class GetMyOrdersHandler(IOrderReader reader, ICurrentUser currentUser)
    : IQueryHandler<GetMyOrdersQuery, Result<PagedResult<OrderSummaryDto>>>
{
    public async ValueTask<Result<PagedResult<OrderSummaryDto>>> Handle(GetMyOrdersQuery query, CancellationToken cancellationToken) =>
        Result<PagedResult<OrderSummaryDto>>.Success(await reader.SearchAsync(
            new OrderSearch(currentUser.RequiredId, Status: null, query.Page, query.PageSize), cancellationToken));
}

public sealed record GetOrderQuery(Guid OrderId) : IQuery<Result<OrderDetailsDto>>;

public sealed class GetOrderHandler(IOrderReader reader, ICurrentUser currentUser)
    : IQueryHandler<GetOrderQuery, Result<OrderDetailsDto>>
{
    public async ValueTask<Result<OrderDetailsDto>> Handle(GetOrderQuery query, CancellationToken cancellationToken)
    {
        var order = await reader.GetAsync(new OrderId(query.OrderId), cancellationToken);

        // Another customer's order is reported as not found, so order ids cannot be probed.
        if (order is null || (!currentUser.IsAdmin && order.CustomerId != currentUser.RequiredId.Value))
            return OrderErrors.NotFound;

        return order;
    }
}

public sealed record CancelMyOrderCommand(Guid OrderId, string Reason) : ICommand<Result>;

public sealed class CancelMyOrderValidator : AbstractValidator<CancelMyOrderCommand>
{
    public CancelMyOrderValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(Order.ReasonMaxLength);
}

public sealed class CancelMyOrderHandler(IOrderRepository orders, ICurrentUser currentUser, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CancelMyOrderCommand, Result>
{
    public async ValueTask<Result> Handle(CancelMyOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null || order.CustomerId != currentUser.RequiredId)
            return OrderErrors.NotFound;

        // Stock is released by the OrderCancelled handler once this commit succeeds.
        var cancelled = order.Cancel(command.Reason, clock.GetUtcNow());
        if (cancelled.IsFailure)
            return cancelled;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RequestPaymentLinkCommand(Guid OrderId) : ICommand<Result<Uri>>;

public sealed class RequestPaymentLinkHandler(IOrderRepository orders, IPaymentGateway payments, ICurrentUser currentUser)
    : ICommandHandler<RequestPaymentLinkCommand, Result<Uri>>
{
    public static readonly Error NotPayable = Error.Conflict("Order.NotPayable", "Only an order waiting for payment can be paid.");

    public async ValueTask<Result<Uri>> Handle(RequestPaymentLinkCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null || order.CustomerId != currentUser.RequiredId)
            return OrderErrors.NotFound;
        if (order.Status is not OrderStatus.PendingPayment)
            return NotPayable;

        return (await payments.CreateSessionAsync(order, cancellationToken)).PaymentUrl;
    }
}
