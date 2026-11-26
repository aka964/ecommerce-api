using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Behaviors;

/// <summary>
/// Runs every FluentValidation validator for the message before the handler. Applies to all
/// commands and queries that return a Result; a failure never reaches the handler.
/// </summary>
public sealed class ValidationBehavior<TMessage, TResponse>(IEnumerable<IValidator<TMessage>> validators)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
    where TResponse : IFailureFactory<TResponse>
{
    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(message, cancellationToken);
            if (!result.IsValid)
            {
                var first = result.Errors[0];
                var description = string.Join(" ", result.Errors.Select(e => e.ErrorMessage).Distinct());
                return TResponse.Failure(Error.Validation($"Validation.{first.PropertyName}", description));
            }
        }

        return await next(message, cancellationToken);
    }
}
