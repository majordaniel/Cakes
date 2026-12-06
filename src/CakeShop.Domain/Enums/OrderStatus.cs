namespace CakeShop.Domain.Enums;

public enum OrderStatus { Draft, PendingPayment, PaymentReview, Confirmed, InProduction, QualityCheck,
    ReadyForCollection, OutForDelivery, Delivered, Collected, Completed, Cancelled, Refunded }

public enum OrderPaymentStatus { Unpaid, PartPaid, Paid, Refunded, PartRefunded }
