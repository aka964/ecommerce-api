using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using Mediator;

namespace ECommerce.Application.Behaviors;

/// <summary>Marks a command or query that only administrators may run.</summary>
public interface IAdminOnly;

/// <summary>
/// Second gate behind the endpoint's authorization policy: an admin-only message from a
/// non-admin caller fails with Forbidden, even if an endpoint forgot its policy.
/// </summary>
public sealed class AuthorizationBehavior<TMessage, TResponse>(ICurrentUser currentUser)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
    where TResponse : IFailureFactory<TResponse>
{
    private static readonly Error NotAdmin = Error.Forbidden("Auth.AdminOnly", "Only administrators can do this.");

    public ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken) =>
        message is IAdminOnly && !currentUser.IsAdmin
            ? ValueTask.FromResult(TResponse.Failure(NotAdmin))
            : next(message, cancellationToken);
}
