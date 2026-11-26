using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using Mediator;

namespace ECommerce.Application.Features.Payments;

/// <summary>Sent by the payment webhook after its signature was verified.</summary>
public sealed record ConfirmPaymentCommand(Guid OrderId, string PaymentReference) : ICommand<Result>;

public sealed class ConfirmPaymentHandler(IOrderRepository orders, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ConfirmPaymentCommand, Result>
{
    public async ValueTask<Result> Handle(ConfirmPaymentCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null)
            return OrderErrors.NotFound;

        // Idempotent: a retried webhook for the same payment succeeds without raising OrderPaid again.
        var paid = order.MarkPaid(command.PaymentReference, clock.GetUtcNow());
        if (paid.IsFailure)
            return paid;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
