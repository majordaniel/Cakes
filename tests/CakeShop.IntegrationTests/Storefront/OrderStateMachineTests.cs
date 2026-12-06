using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Storefront;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class OrderStateMachineTests
{
    private static readonly (OrderStatus From, OrderStatus To)[] ValidTransitions =
    [
        (OrderStatus.Draft, OrderStatus.PendingPayment), (OrderStatus.Draft, OrderStatus.Cancelled),
        (OrderStatus.PendingPayment, OrderStatus.PaymentReview), (OrderStatus.PendingPayment, OrderStatus.Confirmed), (OrderStatus.PendingPayment, OrderStatus.Cancelled),
        (OrderStatus.PaymentReview, OrderStatus.PendingPayment), (OrderStatus.PaymentReview, OrderStatus.Confirmed), (OrderStatus.PaymentReview, OrderStatus.Cancelled),
        (OrderStatus.Confirmed, OrderStatus.InProduction), (OrderStatus.Confirmed, OrderStatus.Cancelled),
        (OrderStatus.InProduction, OrderStatus.QualityCheck), (OrderStatus.InProduction, OrderStatus.Cancelled),
        (OrderStatus.QualityCheck, OrderStatus.InProduction), (OrderStatus.QualityCheck, OrderStatus.ReadyForCollection), (OrderStatus.QualityCheck, OrderStatus.Cancelled),
        (OrderStatus.ReadyForCollection, OrderStatus.OutForDelivery), (OrderStatus.ReadyForCollection, OrderStatus.Collected),
        (OrderStatus.OutForDelivery, OrderStatus.Delivered), (OrderStatus.Delivered, OrderStatus.Completed),
        (OrderStatus.Collected, OrderStatus.Completed), (OrderStatus.Cancelled, OrderStatus.Refunded),
        (OrderStatus.Completed, OrderStatus.Refunded)
    ];

    [Fact]
    public void EveryA8TransitionIsExplicitlyAllowed()
    {
        foreach (var (from, to) in ValidTransitions)
            Assert.True(OrderService.CanTransition(from, to), $"Expected {from} -> {to} to be valid.");
    }

    [Fact]
    public void EveryTransitionNotListedByA8IsRejected()
    {
        foreach (var from in Enum.GetValues<OrderStatus>())
        foreach (var to in Enum.GetValues<OrderStatus>())
            Assert.Equal(ValidTransitions.Contains((from, to)), OrderService.CanTransition(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed, OrderStatus.InProduction, "production.manage")]
    [InlineData(OrderStatus.InProduction, OrderStatus.QualityCheck, "production.manage")]
    [InlineData(OrderStatus.QualityCheck, OrderStatus.ReadyForCollection, "collection.manage")]
    [InlineData(OrderStatus.ReadyForCollection, OrderStatus.OutForDelivery, "delivery.manage")]
    [InlineData(OrderStatus.ReadyForCollection, OrderStatus.Collected, "collection.sign-out")]
    [InlineData(OrderStatus.OutForDelivery, OrderStatus.Delivered, "delivery.update-own")]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Refunded, "refunds.approve")]
    public void StaffTransitionMapsToTheRequiredPermission(OrderStatus from, OrderStatus to, string permission) =>
        Assert.Equal(permission, OrderService.RequiredPermission(from, to));
}
