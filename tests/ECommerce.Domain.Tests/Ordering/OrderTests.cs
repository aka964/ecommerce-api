using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Tests.Ordering;

public sealed class OrderTests
{
    private static readonly DateTimeOffset Later = TestData.Now.AddMinutes(5);

    [Fact]
    public void Place_totals_the_lines_and_raises_OrderPlaced()
    {
        var order = TestData.PlacedOrder(TestData.Line(40m, 2), TestData.Line(15m, 1));

        order.Status.Should().Be(OrderStatus.PendingPayment);
        order.Total.Amount.Should().Be(95m);
        order.OrderNumber.Should().StartWith("ORD-20261126-");
        order.DomainEvents.Should().ContainSingle(e => e is OrderPlaced);
    }

    [Fact]
    public void Place_rejects_an_empty_order()
    {
        Order.Place(UserId.New(), TestData.Address(), [], TestData.Now).Error.Should().Be(OrderErrors.NoLines);
    }

    [Fact]
    public void Place_rejects_mixed_currencies()
    {
        var result = Order.Place(UserId.New(), TestData.Address(),
            [TestData.Line(currency: "USD"), TestData.Line(currency: "EUR")], TestData.Now);

        result.Error.Should().Be(OrderErrors.MixedCurrencies);
    }

    [Fact]
    public void MarkPaid_is_idempotent_for_the_same_payment()
    {
        var order = TestData.PlacedOrder();

        order.MarkPaid("pi_1", Later).IsSuccess.Should().BeTrue();
        order.MarkPaid("pi_1", Later).IsSuccess.Should().BeTrue();

        order.Status.Should().Be(OrderStatus.Paid);
        order.DomainEvents.OfType<OrderPaid>().Should().ContainSingle();
    }

    [Fact]
    public void MarkPaid_rejects_a_second_different_payment()
    {
        var order = TestData.PlacedOrder();
        order.MarkPaid("pi_1", Later);

        order.MarkPaid("pi_2", Later).Error.Should().Be(OrderErrors.AlreadyPaid);
    }

    [Fact]
    public void Ship_requires_a_paid_order()
    {
        var order = TestData.PlacedOrder();

        order.Ship("DHL", "123", Later).IsFailure.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.PendingPayment);
    }

    [Fact]
    public void Follows_the_happy_path_to_delivered()
    {
        var order = TestData.PlacedOrder();

        order.MarkPaid("pi_1", Later);
        order.Ship("DHL", "123", Later).IsSuccess.Should().BeTrue();
        order.MarkDelivered(Later).IsSuccess.Should().BeTrue();

        order.Status.Should().Be(OrderStatus.Delivered);
    }

    [Fact]
    public void Cancel_after_shipping_is_refused()
    {
        var order = TestData.PlacedOrder();
        order.MarkPaid("pi_1", Later);
        order.Ship("DHL", "123", Later);

        order.Cancel("Changed my mind", Later).Error.Should().Be(OrderErrors.AlreadyShipped);
    }

    [Fact]
    public void Cancel_lists_the_stock_to_release()
    {
        var line = TestData.Line(quantity: 3);
        var order = TestData.PlacedOrder(line);

        order.Cancel("Changed my mind", Later);

        var cancelled = order.DomainEvents.OfType<OrderCancelled>().Single();
        cancelled.WasPaid.Should().BeFalse();
        cancelled.Lines.Should().ContainSingle(s => s.VariantId == line.VariantId && s.Quantity == 3);
    }

    [Fact]
    public void ExpireIfUnpaid_waits_for_the_payment_window()
    {
        var order = TestData.PlacedOrder();

        order.ExpireIfUnpaid(TestData.Now + Order.PaymentWindow - TimeSpan.FromSeconds(1)).Should().BeFalse();
        order.ExpireIfUnpaid(TestData.Now + Order.PaymentWindow).Should().BeTrue();

        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void ExpireIfUnpaid_leaves_a_paid_order_alone()
    {
        var order = TestData.PlacedOrder();
        order.MarkPaid("pi_1", Later);

        order.ExpireIfUnpaid(TestData.Now.AddHours(2)).Should().BeFalse();
        order.Status.Should().Be(OrderStatus.Paid);
    }

    [Fact]
    public void Stock_is_released_only_once()
    {
        var order = TestData.PlacedOrder();
        order.Cancel("Changed my mind", Later);

        order.TryMarkStockReleased().Should().BeTrue();
        order.TryMarkStockReleased().Should().BeFalse();
    }
}
