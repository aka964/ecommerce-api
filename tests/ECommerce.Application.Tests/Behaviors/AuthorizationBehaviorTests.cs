using ECommerce.Application.Abstractions;
using ECommerce.Application.Behaviors;
using ECommerce.Application.Features.Catalog;
using ECommerce.Domain.Common;
using FakeItEasy;

namespace ECommerce.Application.Tests.Behaviors;

public sealed class AuthorizationBehaviorTests
{
    private readonly ICurrentUser _currentUser = A.Fake<ICurrentUser>();
    private bool _handlerRan;

    private ValueTask<Result> Next(PublishProductCommand message, CancellationToken ct)
    {
        _handlerRan = true;
        return ValueTask.FromResult(Result.Success());
    }

    [Fact]
    public async Task A_non_admin_is_denied_an_admin_only_command()
    {
        A.CallTo(() => _currentUser.IsAdmin).Returns(false);
        var behavior = new AuthorizationBehavior<PublishProductCommand, Result>(_currentUser);

        var result = await behavior.Handle(new PublishProductCommand(Guid.NewGuid()), Next, CancellationToken.None);

        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _handlerRan.Should().BeFalse();
    }

    [Fact]
    public async Task An_admin_reaches_the_handler()
    {
        A.CallTo(() => _currentUser.IsAdmin).Returns(true);
        var behavior = new AuthorizationBehavior<PublishProductCommand, Result>(_currentUser);

        var result = await behavior.Handle(new PublishProductCommand(Guid.NewGuid()), Next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _handlerRan.Should().BeTrue();
    }

    [Fact]
    public void Every_catalog_write_is_admin_only()
    {
        // Forgetting the marker on a new command fails silently, so pin it down here.
        var writes = typeof(ApplicationAssembly).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(PublishProductCommand).Namespace && t.Name.EndsWith("Command", StringComparison.Ordinal));

        writes.Should().NotBeEmpty().And.OnlyContain(t => typeof(IAdminOnly).IsAssignableFrom(t));
    }
}
