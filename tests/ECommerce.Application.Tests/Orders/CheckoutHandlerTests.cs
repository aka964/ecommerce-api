using ECommerce.Application.Abstractions;
using ECommerce.Application.Features.Orders;
using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;
using FakeItEasy;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace ECommerce.Application.Tests.Orders;

public sealed class CheckoutHandlerTests
{
    private readonly IUserRepository _users = A.Fake<IUserRepository>();
    private readonly ICartRepository _carts = A.Fake<ICartRepository>();
    private readonly IProductRepository _products = A.Fake<IProductRepository>();
    private readonly IOrderRepository _orders = A.Fake<IOrderRepository>();
    private readonly IPaymentGateway _payments = A.Fake<IPaymentGateway>();
    private readonly ICurrentUser _currentUser = A.Fake<ICurrentUser>();
    private readonly IUnitOfWork _unitOfWork = A.Fake<IUnitOfWork>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero));

    private readonly User _customer;
    private readonly AddressId _addressId;
    private readonly Product _product;
    private readonly Cart _cart;

    public CheckoutHandlerTests()
    {
        var now = _clock.GetUtcNow();
        _customer = User.Register(Email.Create("sara@example.test").Value, "Sara", "Ali", "hash", UserRole.Customer, now).Value;
        _addressId = _customer.AddAddress(new AddressDetails("Home", "Sara Ali", "+9647700000000", "12 Main St", "Karbala", null, "Iraq", null)).Value;

        _product = Product.Create("Linen shirt", null, BrandId.New(), CategoryId.New(), Money.Create(40m).Value).Value;
        _product.AddVariant("SHIRT-M", "M", "White", 3);
        _product.Publish();

        _cart = Cart.CreateFor(_customer.Id, now);
        _cart.AddItem(_product.Id, _product.Variants[0].Id, 2, now);

        A.CallTo(() => _currentUser.Id).Returns(_customer.Id);
        A.CallTo(() => _users.GetByIdAsync(_customer.Id, A<CancellationToken>._)).Returns(_customer);
        A.CallTo(() => _carts.GetForCustomerAsync(_customer.Id, A<CancellationToken>._)).Returns(_cart);
        A.CallTo(() => _products.GetByIdsAsync(A<IReadOnlyCollection<ProductId>>._, A<CancellationToken>._)).Returns([_product]);
        A.CallTo(() => _payments.CreateSessionAsync(A<Order>._, A<CancellationToken>._))
            .Returns(new PaymentSession("cs_1", new Uri("https://pay.example.test/cs_1")));
    }

    private CheckoutHandler Handler() => new(
        _users, _carts, _products, _orders, _payments, _currentUser, _unitOfWork, _clock, NullLogger<CheckoutHandler>.Instance);

    [Fact]
    public async Task Places_the_order_reserves_stock_and_empties_the_cart()
    {
        var result = await Handler().Handle(new CheckoutCommand(_addressId.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Total.Should().Be(80m);
        result.Value.PaymentUrl.Should().NotBeNull();
        _product.Variants[0].StockOnHand.Should().Be(1);
        _cart.IsEmpty.Should().BeTrue();
        A.CallTo(() => _orders.Add(A<Order>.That.Matches(o => o.CustomerId == _customer.Id))).MustHaveHappenedOnceExactly();
        A.CallTo(() => _unitOfWork.SaveChangesAsync(A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task An_empty_cart_cannot_be_checked_out()
    {
        _cart.Clear(_clock.GetUtcNow());

        var result = await Handler().Handle(new CheckoutCommand(_addressId.Value), CancellationToken.None);

        result.Error.Should().Be(CartErrors.Empty);
        A.CallTo(() => _unitOfWork.SaveChangesAsync(A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task An_address_that_is_not_the_customers_is_not_found()
    {
        var result = await Handler().Handle(new CheckoutCommand(Guid.NewGuid()), CancellationToken.None);

        result.Error.Should().Be(UserErrors.AddressNotFound);
    }

    [Fact]
    public async Task Nothing_is_saved_when_stock_runs_short()
    {
        _cart.ChangeQuantity(_product.Variants[0].Id, 5, _clock.GetUtcNow());

        var result = await Handler().Handle(new CheckoutCommand(_addressId.Value), CancellationToken.None);

        result.Error.Code.Should().Be("Stock.Insufficient");
        A.CallTo(() => _orders.Add(A<Order>._)).MustNotHaveHappened();
        A.CallTo(() => _unitOfWork.SaveChangesAsync(A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task A_concurrent_stock_change_asks_the_customer_to_retry()
    {
        A.CallTo(() => _unitOfWork.SaveChangesAsync(A<CancellationToken>._)).Throws(new ConcurrencyConflictException("stock row changed"));

        var result = await Handler().Handle(new CheckoutCommand(_addressId.Value), CancellationToken.None);

        result.Error.Should().Be(CheckoutHandler.StockChanged);
    }

    [Fact]
    public async Task The_order_survives_a_payment_provider_outage()
    {
        A.CallTo(() => _payments.CreateSessionAsync(A<Order>._, A<CancellationToken>._)).Throws(new HttpRequestException("down"));

        var result = await Handler().Handle(new CheckoutCommand(_addressId.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PaymentUrl.Should().BeNull();
    }
}
