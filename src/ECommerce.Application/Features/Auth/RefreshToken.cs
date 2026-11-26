using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Auth;

public sealed record RefreshTokenCommand(string RefreshToken) : ICommand<Result<AuthTokens>>;

public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(200);
}

public sealed class RefreshTokenHandler(
    IUserRepository users,
    ITokenService tokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RefreshTokenCommand, Result<AuthTokens>>
{
    public async ValueTask<Result<AuthTokens>> Handle(RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var presentedHash = tokens.HashRefreshToken(command.RefreshToken);

        var user = await users.GetByRefreshTokenHashAsync(presentedHash, cancellationToken);
        if (user is null)
            return UserErrors.RefreshTokenInvalid;

        var replacement = tokens.CreateRefreshToken();
        var rotated = user.RotateRefreshToken(presentedHash, replacement.Hash, now, tokens.RefreshTokenLifetime);

        // Save even on failure: detecting a reused token revokes the whole family.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (rotated.IsFailure)
            return rotated.Error;

        var accessToken = tokens.CreateAccessToken(user);
        return new AuthTokens(accessToken.Value, accessToken.ExpiresAt, replacement.Value);
    }
}
