using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Auth;

public sealed record AuthTokens(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken);

public sealed record LoginCommand(string Email, string Password) : ICommand<Result<AuthTokens>>;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(Domain.Users.Email.MaxLength);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class LoginHandler(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ITokenService tokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<LoginCommand, Result<AuthTokens>>
{
    public async ValueTask<Result<AuthTokens>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var email = Email.Create(command.Email);
        var user = email.IsSuccess ? await users.GetByEmailAsync(email.Value, cancellationToken) : null;

        if (user is null)
        {
            passwordHasher.Verify(command.Password, hash: null);
            return UserErrors.InvalidCredentials;
        }

        if (user.IsLockedOut(now))
            return UserErrors.LockedOut;

        if (!passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            user.RecordFailedLogin(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return UserErrors.InvalidCredentials;
        }

        user.RecordSuccessfulLogin();
        var refreshToken = tokens.CreateRefreshToken();
        user.IssueRefreshToken(refreshToken.Hash, now, tokens.RefreshTokenLifetime);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = tokens.CreateAccessToken(user);
        return new AuthTokens(accessToken.Value, accessToken.ExpiresAt, refreshToken.Value);
    }
}
