namespace CakeShop.Domain.Enums;

public enum PaymentMethod { Gateway, BankTransfer, Cash, Pos, Wallet }
public enum PaymentState { Pending, PendingReview, Confirmed, Failed, Abandoned, Rejected }
public enum PaymentTransactionState { Received, Processed, Duplicate, Invalid, AmountMismatch, Failed }
public enum RefundRecordStatus { Requested, Approved, Rejected, Processing, Paid, Failed }
