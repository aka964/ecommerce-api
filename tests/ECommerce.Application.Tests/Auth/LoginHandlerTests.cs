using ECommerce.Application.Abstractions;
using ECommerce.Application.Features.Auth;
using ECommerce.Domain.Users;
using FakeItEasy;
using Microsoft.Extensions.Time.Testing;

namespace ECommerce.Application.Tests.Auth;

public sealed class LoginHandlerTests
{
    private readonly IUserRepository _users = A.Fake<IUserRepository>();
    private readonly IPasswordHasher _hasher = A.Fake<IPasswordHasher>();
    private readonly ITokenService _tokens = A.Fake<ITokenService>();
    private readonly IUnitOfWork _unitOfWork = A.Fake<IUnitOfWork>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero));
    private readonly User _user;

    public LoginHandlerTests()
    {
        _user = User.Register(Email.Create("sara@example.test").Value, "Sara", "Ali", "stored-hash", UserRole.Customer, _clock.GetUtcNow()).Value;
        A.CallTo(() => _users.GetByEmailAsync(A<Email>.That.Matches(e => e.Value == "sara@example.test"), A<CancellationToken>._)).Returns(_user);
        A.CallTo(() => _tokens.CreateRefreshToken()).Returns(new NewRefreshToken("refresh", "refresh-hash"));
        A.CallTo(() => _tokens.CreateAccessToken(_user)).Returns(new AccessToken("access", _clock.GetUtcNow().AddMinutes(15)));
        A.CallTo(() => _tokens.RefreshTokenLifetime).Returns(TimeSpan.FromDays(14));
    }

    private LoginHandler Handler() => new(_users, _hasher, _tokens, _unitOfWork, _clock);

    [Fact]
    public async Task Valid_credentials_return_tokens()
    {
        A.CallTo(() => _hasher.Verify("secret", "stored-hash")).Returns(true);

        var result = await Handler().Handle(new LoginCommand("Sara@Example.test", "secret"), CancellationToken.None);

        result.Value.AccessToken.Should().Be("access");
        _user.RefreshTokens.Should().ContainSingle(t => t.TokenHash == "refresh-hash");
    }

    [Fact]
    public async Task An_unknown_email_gets_the_same_error_as_a_wrong_password()
    {
        var result = await Handler().Handle(new LoginCommand("nobody@example.test", "secret"), CancellationToken.None);

        result.Error.Should().Be(UserErrors.InvalidCredentials);
        A.CallTo(() => _hasher.Verify("secret", null)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        A.CallTo(() => _hasher.Verify(A<string>._, A<string?>._)).Returns(false);

        for (var i = 0; i < User.MaxFailedLogins; i++)
            await Handler().Handle(new LoginCommand("sara@example.test", "wrong"), CancellationToken.None);

        A.CallTo(() => _hasher.Verify(A<string>._, A<string?>._)).Returns(true);
        var result = await Handler().Handle(new LoginCommand("sara@example.test", "secret"), CancellationToken.None);

        result.Error.Should().Be(UserErrors.LockedOut);
    }
}
