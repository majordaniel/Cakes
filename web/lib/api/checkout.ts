export type CartNotice = { code: string; message: string; cartItemId?: string | null; previousPrice?: number | null; currentPrice?: number | null };
export type CartItem = {
  id: string; productId: string; name: string; slug: string; optionValueIds: string[]; addOnIds: string[];
  messageOnCake?: string | null; referenceImageUrl?: string | null; quantity: number; unitPrice: number; lineTotal: number; isAvailable: boolean;
};
export type Cart = {
  id: string; branchId: string; fulfilmentType: "pickup" | "delivery"; deliveryZoneId?: string | null;
  deliveryAddress?: string | null; items: CartItem[]; subtotal: number; notices: CartNotice[];
  couponCode?: string | null; discountTotal: number; freeDelivery: boolean; couponBannerText?: string | null;
};
export type CartItemInput = {
  branchId: string; fulfilmentType: "pickup" | "delivery"; deliveryZoneId?: string | null; deliveryAddress?: string | null;
  productId: string; optionValueIds: string[]; addOnIds: string[]; messageOnCake?: string | null; referenceImageUrl?: string | null; quantity: number;
};
export type CartContextInput = { branchId: string; fulfilmentType: "pickup" | "delivery"; deliveryZoneId?: string | null; deliveryAddress?: string | null };
export type CartConflict = {
  code: "CART_MERGE_CONFLICT"; message: string; choices: Array<"visitor" | "customer">; visitorCart: Cart; customerCart: Cart;
};
export type AvailableSlot = { id: string; startsAt: string; endsAt: string; remainingOrders: number; remainingProductionUnits: number };
export type AvailableDay = { date: string; timeSlots: AvailableSlot[] };
export type Availability = { branchId: string; fromDate: string; throughDate: string; dates: AvailableDay[] };
export type OrderCreated = {
  id: string; orderNumber: string; status: string; paymentStatus: string; branchId: string; fulfilmentType: string;
  deliveryZoneId?: string | null; requestedDate: string; timeSlotId: string; subtotal: number; discountTotal: number;
  deliveryFee: number; taxTotal: number; grandTotal: number; minimumDepositAmount: number; amountPaid: number; balanceDue: number;
};
export type PaymentInitiation = {
  paymentId: string; reference: string; provider: string; amount: number; currency: string; status: string; paymentUrl?: string | null;
};
export type BankInstructions = {
  orderId: string; orderNumber: string; amountDue: number; minimumPayment: number; currency: string;
  accounts: Array<{ id: string; bankName: string; accountName: string; accountNumber: string; instructions?: string | null }>;
};

export class StoreRequestError extends Error {
  constructor(message: string, readonly status: number, readonly code?: string, readonly payload?: unknown) { super(message); }
}
