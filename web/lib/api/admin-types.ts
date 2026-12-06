import type { components } from "@/lib/api/generated/schema";

type ApiSchemas = components["schemas"];
export type Page<T> = { items: T[]; page: number; pageSize: number; total: number; totalPages: number };
export type Branch = ApiSchemas["BranchResponse"];
export type BranchRequest = ApiSchemas["BranchRequest"];
export type OpeningHours = ApiSchemas["OpeningHoursResponse"];
export type OpeningHoursRequest = ApiSchemas["OpeningHoursRequest"];
export type Holiday = ApiSchemas["HolidayResponse"];
export type HolidayRequest = ApiSchemas["HolidayRequest"];
export type Capacity = Omit<ApiSchemas["CapacityResponse"], "capacityDate" | "defaultDayOfWeek"> & { capacityDate: string | null; defaultDayOfWeek: number | null };
export type CapacityRequest = ApiSchemas["CapacityRequest"];
export type DeliveryZone = ApiSchemas["DeliveryZoneResponse"];
export type DeliveryZoneRequest = ApiSchemas["DeliveryZoneRequest"];
export type TimeSlot = Omit<ApiSchemas["TimeSlotResponse"], "dayOfWeek"> & { dayOfWeek: number | null };
export type TimeSlotRequest = ApiSchemas["TimeSlotRequest"];
export type Category = ApiSchemas["CategoryResponse"];
export type CategoryRequest = ApiSchemas["CategoryRequest"];
export type Product = ApiSchemas["ProductResponse"];
export type ProductRequest = ApiSchemas["ProductRequest"];
export type ProductImage = ApiSchemas["ProductImageResponse"];
export type OptionGroup = ApiSchemas["OptionGroupResponse"];
export type OptionGroupRequest = ApiSchemas["OptionGroupRequest"];
export type OptionValue = ApiSchemas["OptionValueResponse"];
export type OptionValueRequest = ApiSchemas["OptionValueRequest"];
export type BranchProduct = ApiSchemas["BranchProductResponse"];
export type BranchProductRequest = ApiSchemas["BranchProductRequest"];
export type AddOn = ApiSchemas["AddOnResponse"];
export type AddOnRequest = ApiSchemas["AddOnRequest"];
export type ProductAddOn = ApiSchemas["ProductAddOnResponse"];
export type ProductAddOnRequest = ApiSchemas["ProductAddOnRequest"];

export type AdminOrderStatus = "Draft" | "PendingPayment" | "PaymentReview" | "Confirmed" | "InProduction" | "QualityCheck" | "ReadyForCollection" | "OutForDelivery" | "Delivered" | "Collected" | "Completed" | "Cancelled" | "Refunded";
export type AdminOrderQuery = { branchId?: string; status?: string; from?: string; to?: string; channel?: string; fulfilmentType?: string; search?: string; page?: number; pageSize?: number };
export type AdminOrderListItem = {
  id: string; orderNumber: string; customerName: string | null; customerPhone: string | null; branchId: string;
  channel: string; fulfilmentType: string; requestedDate: string; status: AdminOrderStatus | string;
  paymentStatus: string; grandTotal: number; amountPaid: number; balanceDue: number; createdAt: string;
};
export type AdminOrderPage = Page<AdminOrderListItem>;
export type AdminOrderTimelineItem = { previousStatus: string | null; newStatus: string; actorType: string; reason: string | null; changedAtUtc: string };
export type AdminOrderLine = {
  id: string; productId: string; productName: string; quantity: number; unitPrice: number; lineTotal: number;
  messageOnCake: string | null; designNotes: string | null;
  options: { groupName: string; valueName: string; kind: string; priceAdjustment: number }[];
  addOns: { name: string; unitPrice: number }[];
};
export type AdminOrderDetail = {
  id: string; orderNumber: string; customerId: string | null; customerName: string | null; customerPhone: string | null;
  customerEmail: string | null; branchId: string; channel: string; fulfilmentType: string; deliveryZoneId: string | null;
  requestedDate: string; timeSlotId: string; status: AdminOrderStatus | string; paymentStatus: string;
  subtotal: number; discountTotal: number; deliveryFee: number; taxTotal: number; grandTotal: number; amountPaid: number;
  balanceDue: number; recipientName: string | null; recipientPhone: string | null; deliveryAddress: string | null;
  giftMessage: string | null; notes: string | null; createdAt: string; items: AdminOrderLine[]; timeline: AdminOrderTimelineItem[];
  orderNotes: { id: string; body: string; isCustomerVisible: boolean; createdByUserId: string | null; createdAt: string }[];
  attachments: { id: string; orderItemId: string | null; url: string; kind: string; fileName: string | null; createdAt: string }[];
  payments: { id: string; method: string; provider: string; reference: string; amount: number; status: string; initiatedAtUtc: string; confirmedAtUtc: string | null }[];
};
export type OrderCustomerLookupResult = { id: string; name: string; phone: string | null; email: string | null; hasAccount: boolean };
export type AssistedOrderRequest = {
  customer: { customerId: string | null; name: string; phone: string | null; email: string | null };
  branchId: string; fulfilmentType: "pickup" | "delivery"; deliveryZoneId: string | null; deliveryAddress: string | null;
  requestedDate: string; timeSlotId: string; channel: "Phone" | "WhatsApp" | "Instagram" | "WalkIn";
  items: { productId: string; optionValueIds: string[]; addOnIds: string[]; messageOnCake: string | null; designNotes: string | null; referenceImageUrl: string | null; quantity: number }[];
  notes: string | null; payment: { method: "Cash" | "Pos" | "BankTransfer" | "Gateway"; amount: number | null; provider: string | null; reference: string | null } | null;
};
export type AssistedOrderResponse = { order: AdminOrderDetail; paymentUrl: string | null };
export type TransitionOrderRequest = { reason: string };
export type AddOrderNoteRequest = { body: string; isCustomerVisible: boolean };
export type AddOrderAttachmentRequest = { orderItemId: string | null; url: string; kind: string; fileName: string | null };
export type EditOrderRequest = {
  recipientName: string | null; recipientPhone: string | null; deliveryAddress: string | null; requestedDate: string | null;
  timeSlotId: string | null; giftMessage: string | null; notes: string | null;
  items: { orderItemId: string; messageOnCake: string | null; designNotes: string | null }[] | null;
  managerOverride: boolean; overrideReason: string | null;
};
export type ReassignOrderBranchRequest = { branchId: string; reason: string };
export type CancelOrderRequest = { reason: string };
export type RefundRecordResponse = { id: string; orderId: string; amount: number; reason: string; status: string; createdAt: string; reviewedByUserId: string | null; reviewedAtUtc: string | null; reviewNote: string | null };
export type PaymentResponse = {
  id: string; orderId: string | null; amount: number; currency: string; method: string; provider: string;
  reference: string; status: string; proofUrl: string | null; initiatedAtUtc: string; confirmedAtUtc: string | null;
};
export type PaymentReviewRequest = { note: string | null };
export type StoreAvailability = {
  branchId: string; fromDate: string; throughDate: string;
  dates: { date: string; timeSlots: { id: string; startsAt: string; endsAt: string; remainingOrders: number; remainingProductionUnits: number }[] }[];
};

export type ProductionStatus = "Queued" | "Baking" | "Cooling" | "Decorating" | "Ready" | "OnHold" | "Remake";
export type ProductionAssignee = { id: string; fullName: string; email: string | null };
export type ProductionTicket = {
  id: string; orderId: string; orderNumber: string; orderItemId: string; productId: string; productName: string;
  quantity: number; branchId: string; assignedBakerUserId: string | null; assignedDecoratorUserId: string | null;
  dueDate: string; dueTime: string; status: ProductionStatus; priority: string; isUrgent: boolean;
  options: { group: string; value: string; kind: string; priceAdjustment: number }[]; messageOnCake: string | null;
  designNotes: string | null; allergens: string | null; referenceImages: string[];
  history: { id: string; previousStatus: ProductionStatus | null; newStatus: ProductionStatus; changedByUserId: string | null; changedAtUtc: string; reason: string | null }[];
};
export type ProductionTicketPage = { items: ProductionTicket[]; page: number; pageSize: number; totalCount: number };
export type DailyBakeSheetLine = { productId: string; productName: string; size: string | null; variety: string | null; ticketCount: number; totalQuantity: number; hasUrgentTicket: boolean };
export type ProductionCapacity = { branchId: string; date: string; capacityUnits: number; bookedUnits: number; availableUnits: number };
export type CollectionQueueItem = { orderId: string; orderNumber: string; customerName: string | null; customerPhone: string | null; branchId: string; branchName: string; fulfilmentType: string; requestedDate: string; dueTime: string; itemCount: number; balanceDue: number; createdAt: string };
export type CollectionQueuePage = { items: CollectionQueueItem[]; page: number; pageSize: number; totalCount: number };
export type CollectionChecklist = { orderId: string; orderNumber: string; customerName: string | null; items: { key: string; category: string; label: string; expectedValue: string; isChecked: boolean; canPass: boolean }[]; balanceDue: number; balanceCleared: boolean };
export type CollectionCheckRequest = { passed: boolean; checkedItems: Record<string, boolean>; reason: string | null; failureDisposition: "Remake" | "OnHold" | null };
export type CollectionSlip = { printLogId: string; orderNumber: string; customerName: string | null; customerPhone: string | null; items: { productName: string; quantity: number; size: string; variety: string; colour: string; messageOnCake: string | null; designNotes: string | null; allergens: string | null; addOns: string[] }[]; fulfilmentLine: string; qrBarcodeValue: string; grandTotal: number; amountPaid: number; balanceDue: number; printedAtUtc: string };
export type CollectionSignOut = { orderId: string; orderNumber: string; pickupCode: string; signedOutByUserId: string; signedOutAtUtc: string; status: string };
export type LogisticsOrder = { orderId: string; orderNumber: string; deliveryId: string | null; branchId: string; branchName: string; fulfilmentType: string; requestedDate: string; orderStatus: string; deliveryStatus: string | null; riderUserId: string | null; customerName: string | null; customerPhone: string | null; deliveryAddress: string | null; etaAtUtc: string | null; balanceDue: number };
export type LogisticsOrdersPage = { items: LogisticsOrder[]; page: number; pageSize: number; totalCount: number };
export type Rider = { id: string; fullName: string; phone: string | null; email: string };
export type RiderDelivery = { deliveryId: string; orderId: string; orderNumber: string; branchId: string; branchName: string; zoneName: string | null; deliveryStatus: string; orderStatus: string; scheduledAtUtc: string; etaAtUtc: string; customerName: string | null; customerPhone: string | null; deliveryAddress: string | null; notes: string | null; items: string[] };
export type RiderDeliveryPage = { items: RiderDelivery[]; page: number; pageSize: number; totalCount: number };
export type DeliveryStatusCheck = { orderId: string; orderNumber: string; fulfilmentType: string; orderStatus: string; deliveryStatus: string | null; passedCollectionSignOut: boolean; customerName: string | null; deliveryAddress: string | null; etaAtUtc: string | null; riderName: string | null };
export type DeliveryResponse = { deliveryId: string; orderId: string; riderUserId?: string; deliveryStatus: string; orderStatus: string; etaAtUtc: string | null; changedAtUtc: string | null; scheduledAtUtc?: string; photoUrl?: string };
