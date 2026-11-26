using ECommerce.Domain.Users;

namespace ECommerce.Domain.Tests.Users;

public sealed class UserTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    [Fact]
    public void Register_raises_UserRegistered()
    {
        TestData.Customer().DomainEvents.Should().ContainSingle(e => e is UserRegistered);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public void Email_rejects_invalid_addresses(string value)
    {
        Email.Create(value).Error.Should().Be(UserErrors.EmailInvalid);
    }

    [Fact]
    public void Locks_out_after_repeated_failed_logins()
    {
        var user = TestData.Customer();

        for (var i = 0; i < User.MaxFailedLogins; i++)
            user.RecordFailedLogin(TestData.Now);

        user.IsLockedOut(TestData.Now).Should().BeTrue();
        user.IsLockedOut(TestData.Now + User.LockoutDuration).Should().BeFalse();
    }

    [Fact]
    public void RotateRefreshToken_replaces_the_token()
    {
        var user = TestData.Customer();
        user.IssueRefreshToken("t1", TestData.Now, Lifetime);

        user.RotateRefreshToken("t1", "t2", TestData.Now, Lifetime).IsSuccess.Should().BeTrue();

        user.RefreshTokens.Single(t => t.TokenHash == "t1").IsActive(TestData.Now).Should().BeFalse();
        user.RefreshTokens.Single(t => t.TokenHash == "t2").IsActive(TestData.Now).Should().BeTrue();
    }

    [Fact]
    public void Reusing_a_rotated_token_revokes_the_whole_family()
    {
        var user = TestData.Customer();
        user.IssueRefreshToken("t1", TestData.Now, Lifetime);
        user.RotateRefreshToken("t1", "t2", TestData.Now, Lifetime);

        user.RotateRefreshToken("t1", "t3", TestData.Now, Lifetime).Error.Should().Be(UserErrors.RefreshTokenReused);

        user.RefreshTokens.Should().OnlyContain(t => !t.IsActive(TestData.Now));
    }

    [Fact]
    public void An_expired_refresh_token_is_rejected()
    {
        var user = TestData.Customer();
        user.IssueRefreshToken("t1", TestData.Now, Lifetime);

        user.RotateRefreshToken("t1", "t2", TestData.Now + Lifetime, Lifetime).Error.Should().Be(UserErrors.RefreshTokenInvalid);
    }

    [Fact]
    public void ChangePassword_signs_out_every_device()
    {
        var user = TestData.Customer();
        user.IssueRefreshToken("t1", TestData.Now, Lifetime);
        user.IssueRefreshToken("t2", TestData.Now, Lifetime);

        user.ChangePassword("new-hash", TestData.Now);

        user.RefreshTokens.Should().OnlyContain(t => !t.IsActive(TestData.Now));
    }

    [Fact]
    public void ShippingAddressFor_does_not_find_another_users_address()
    {
        var owner = TestData.Customer();
        var addressId = owner.AddAddress(new AddressDetails("Home", "Sara Ali", "+9647700000000", "12 Main St", "Karbala", null, "Iraq", null)).Value;

        TestData.Customer().ShippingAddressFor(addressId).Error.Should().Be(UserErrors.AddressNotFound);
        owner.ShippingAddressFor(addressId).IsSuccess.Should().BeTrue();
    }
}
