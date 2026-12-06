using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Storefront;

namespace CakeShop.UnitTests;

public sealed class CustomerOrderActionAvailabilityTests
{
    [Theory]
    [InlineData(OrderStatus.Draft, "downloadInvoice")]
    [InlineData(OrderStatus.PendingPayment, "cancel,requestChange,pay,uploadProof,downloadInvoice")]
    [InlineData(OrderStatus.PaymentReview, "cancel,requestChange,pay,uploadProof,downloadInvoice")]
    [InlineData(OrderStatus.Confirmed, "cancel,requestChange,pay,uploadProof,reorder,downloadInvoice")]
    [InlineData(OrderStatus.InProduction, "requestCancellation,requestChange,pay,uploadProof,reorder,downloadInvoice")]
    [InlineData(OrderStatus.QualityCheck, "requestCancellation,requestChange,pay,uploadProof,reorder,downloadInvoice")]
    [InlineData(OrderStatus.ReadyForCollection, "pay,uploadProof,reorder,downloadInvoice")]
    [InlineData(OrderStatus.OutForDelivery, "pay,uploadProof,reorder,downloadInvoice")]
    [InlineData(OrderStatus.Delivered, "confirmReceipt,reportIssue,reorder,downloadInvoice")]
    [InlineData(OrderStatus.Collected, "confirmReceipt,reportIssue,reorder,downloadInvoice")]
    [InlineData(OrderStatus.Completed, "review,reorder,downloadInvoice")]
    [InlineData(OrderStatus.Cancelled, "reorder,downloadInvoice")]
    [InlineData(OrderStatus.Refunded, "reorder,downloadInvoice")]
    public void AvailableActionsAreComputedForEveryOrderStatus(OrderStatus status, string expectedCsv)
    {
        var expected = expectedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal).ToArray();
        var actual = OrderService.ComputeCustomerAvailableActions(status, beforeCutoff: true, hasBalance: true,
            hasUnsubmittedBankTransfer: true, hasPendingCancellation: false, hasPendingChange: false,
            hasInvoice: true, hasItems: true, hasOpenIssue: false).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CutoffIsExclusiveAtTheConfiguredBoundary()
    {
        var slotLocal = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Unspecified);
        var boundary = slotLocal.AddHours(-24);

        Assert.True(OrderService.IsBeforeCancellationCutoff(boundary.AddTicks(-1), slotLocal, 24));
        Assert.False(OrderService.IsBeforeCancellationCutoff(boundary, slotLocal, 24));
        Assert.False(OrderService.IsBeforeCancellationCutoff(boundary.AddTicks(1), slotLocal, 24));
    }

    [Theory]
    [InlineData("Full", 0, 40, 0, "OriginalPaymentMethod")]
    [InlineData("FeePercentage", 15, 34, 6, "OriginalPaymentMethod")]
    [InlineData("DepositNonRefundable", 0, 20, 20, "OriginalPaymentMethod")]
    [InlineData("StoreCreditOnly", 0, 40, 0, "StoreCredit")]
    public void CancellationQuoteHonoursTenantRefundPolicy(string policy, decimal feePercent,
        decimal expectedRefund, decimal expectedFee, string destination)
    {
        var order = new Order { GrandTotal = 100m, MinimumDepositAmount = 20m };
        order.ApplyConfirmedPaymentTotal(40m);

        var quote = OrderService.BuildCancellationQuote(order, policy, feePercent);

        Assert.Equal(expectedRefund, quote.RefundAmount);
        Assert.Equal(expectedFee, quote.FeeAmount);
        Assert.Equal(destination, quote.Destination);
        Assert.Equal(policy, quote.Policy);
    }
}
