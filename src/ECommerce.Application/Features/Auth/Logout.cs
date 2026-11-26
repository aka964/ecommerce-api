using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Auth;

public sealed record LogoutCommand(string RefreshToken) : ICommand<Result>;

public sealed class LogoutValidator : AbstractValidator<LogoutCommand>
{
    public LogoutValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(200);
}

public sealed class LogoutHandler(
    IUserRepository users,
    ICurrentUser currentUser,
    ITokenService tokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<LogoutCommand, Result>
{
    public async ValueTask<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        var hash = tokens.HashRefreshToken(command.RefreshToken);
        var user = await users.GetByRefreshTokenHashAsync(hash, cancellationToken);

        // Only the token's owner can revoke it. Unknown tokens succeed silently: logout is idempotent.
        if (user is not null && user.Id == currentUser.RequiredId)
        {
            user.RevokeRefreshToken(hash, clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
