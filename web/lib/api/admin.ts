import type { AddOn, AddOnRequest, AdminOrderDetail, AdminOrderPage, AdminOrderQuery, AssistedOrderRequest, AssistedOrderResponse, Branch, BranchProduct, BranchProductRequest, BranchRequest, CancelOrderRequest, Capacity, CapacityRequest, Category, CategoryRequest, DeliveryZone, DeliveryZoneRequest, EditOrderRequest, Holiday, HolidayRequest, OpeningHours, OpeningHoursRequest, OptionGroup, OptionGroupRequest, OptionValue, OptionValueRequest, OrderCustomerLookupResult, Page, PaymentResponse, PaymentReviewRequest, Product, ProductAddOn, ProductAddOnRequest, ProductRequest, ReassignOrderBranchRequest, RefundRecordResponse, StoreAvailability, TimeSlot, TimeSlotRequest, TransitionOrderRequest, AddOrderNoteRequest, AddOrderAttachmentRequest } from "@/lib/api/admin-types";
import type { CollectionCheckRequest, CollectionChecklist, CollectionQueuePage, CollectionSignOut, CollectionSlip, DailyBakeSheetLine, DeliveryResponse, DeliveryStatusCheck, LogisticsOrdersPage, ProductionAssignee, ProductionCapacity, ProductionTicketPage, Rider, RiderDeliveryPage } from "@/lib/api/admin-types";

export type CouponScopeInput = { type: "Product" | "Category" | "Branch"; id: string };
export type CouponRequest = { code: string; name: string; type: "Percentage" | "Fixed" | "FreeDelivery"; value: number; maximumDiscount: number | null; minimumOrder: number; startsAtUtc: string; endsAtUtc: string; globalUsageLimit: number | null; perCustomerUsageLimit: number | null; isActive: boolean; isAutoApply: boolean; bannerText: string | null; scopes: CouponScopeInput[] };
export type Coupon = CouponRequest & { id: string; usageCount: number; sales: number; estimatedSalesUplift: number; discountIssued: number };
export type CouponPage = { items: Coupon[]; page: number; pageSize: number; total: number };

export class ApiError extends Error {
  constructor(message: string, readonly status: number, readonly code?: string) { super(message); }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/auth/admin${path}`, { ...init, cache: "no-store", headers: { ...(init?.body instanceof FormData ? {} : { "content-type": "application/json" }), ...init?.headers } });
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { message?: string; code?: string; title?: string } | null;
    throw new ApiError(body?.message ?? body?.title ?? `Request failed (${response.status})`, response.status, body?.code);
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}
const json = (method: string, body: unknown): RequestInit => ({ method, body: JSON.stringify(body) });
const query = (values: Record<string, string | number | boolean | null | undefined>) => {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== null && value !== "") params.set(key, String(value));
  return params.size ? `?${params}` : "";
};

export const adminApi = {
  coupons: (page = 1, search?: string) => request<CouponPage>(`/v1/admin/coupons${query({ page, pageSize: 100, search })}`),
  createCoupon: (body: CouponRequest) => request<Coupon>("/v1/admin/coupons", json("POST", body)),
  updateCoupon: (id: string, body: CouponRequest) => request<Coupon>(`/v1/admin/coupons/${id}`, json("PUT", body)),
  setCouponActive: (id: string, active: boolean) => request<void>(`/v1/admin/coupons/${id}/active`, json("PUT", active)),
  branches: (page = 1) => request<Page<Branch>>(`/v1/admin/branches${query({ page, pageSize: 100 })}`),
  branch: (id: string) => request<Branch>(`/v1/admin/branches/${id}`),
  saveBranch: (id: string | null, data: BranchRequest) => request<Branch>(id ? `/v1/admin/branches/${id}` : "/v1/admin/branches", json(id ? "PUT" : "POST", data)),
  openingHours: (id: string) => request<Page<OpeningHours>>(`/v1/admin/branches/${id}/opening-hours?pageSize=100`),
  saveOpeningHours: (id: string, data: OpeningHoursRequest) => request<OpeningHours>(`/v1/admin/branches/${id}/opening-hours`, json("PUT", data)),
  holidays: (id: string) => request<Page<Holiday>>(`/v1/admin/branches/${id}/holidays?pageSize=100`),
  createHoliday: (id: string, data: HolidayRequest) => request<Holiday>(`/v1/admin/branches/${id}/holidays`, json("POST", data)),
  deleteHoliday: (branch: string, id: string) => request<void>(`/v1/admin/branches/${branch}/holidays/${id}`, { method: "DELETE" }),
  capacities: (id: string) => request<Page<Capacity>>(`/v1/admin/branches/${id}/capacity?pageSize=100`),
  saveCapacity: (branch: string, id: string | null, data: CapacityRequest) => request<Capacity>(`/v1/admin/branches/${branch}/capacity${id ? `/${id}` : ""}`, json(id ? "PUT" : "POST", data)),
  deleteCapacity: (branch: string, id: string) => request<void>(`/v1/admin/branches/${branch}/capacity/${id}`, { method: "DELETE" }),
  zones: () => request<Page<DeliveryZone>>("/v1/admin/delivery-zones?pageSize=100"),
  createZone: (data: DeliveryZoneRequest) => request<DeliveryZone>("/v1/admin/delivery-zones", json("POST", data)),
  branchZones: (id: string) => request<Page<DeliveryZone>>(`/v1/admin/branches/${id}/delivery-zones?pageSize=100`),
  mapZone: (branch: string, deliveryZoneId: string) => request<void>(`/v1/admin/branches/${branch}/delivery-zones`, json("POST", { deliveryZoneId })),
  unmapZone: (branch: string, zone: string) => request<void>(`/v1/admin/branches/${branch}/delivery-zones/${zone}`, { method: "DELETE" }),
  timeSlots: (id: string) => request<Page<TimeSlot>>(`/v1/admin/branches/${id}/time-slots?pageSize=100`),
  saveTimeSlot: (branch: string, id: string | null, data: TimeSlotRequest) => request<TimeSlot>(`/v1/admin/branches/${branch}/time-slots${id ? `/${id}` : ""}`, json(id ? "PUT" : "POST", data)),
  deleteTimeSlot: (branch: string, id: string) => request<void>(`/v1/admin/branches/${branch}/time-slots/${id}`, { method: "DELETE" }),
  categories: () => request<Page<Category>>("/v1/admin/categories?pageSize=100&includeRoot=true"),
  saveCategory: (id: string | null, data: CategoryRequest) => request<Category>(id ? `/v1/admin/categories/${id}` : "/v1/admin/categories", json(id ? "PUT" : "POST", data)),
  reorderCategories: (parentCategoryId: string | null, categoryIds: string[]) => request<void>("/v1/admin/categories/reorder", json("PUT", { parentCategoryId, categoryIds })),
  products: (search?: string) => request<Page<Product>>(`/v1/admin/products${query({ pageSize: 100, search })}`),
  product: (id: string) => request<Product>(`/v1/admin/products/${id}`),
  saveProduct: (id: string | null, data: ProductRequest) => request<Product>(id ? `/v1/admin/products/${id}` : "/v1/admin/products", json(id ? "PUT" : "POST", data)),
  updateProductCategories: (id: string, categoryIds: string[]) => request<void>(`/v1/admin/products/${id}/categories`, json("PUT", { categoryIds })),
  uploadImage: (id: string, file: File, altText: string, makePrimary: boolean) => { const data = new FormData(); data.append("file", file); data.append("altText", altText); data.append("makePrimary", String(makePrimary)); return request<Product["images"][number]>(`/v1/admin/products/${id}/images`, { method: "POST", body: data }); },
  deleteImage: (product: string, image: string) => request<void>(`/v1/admin/products/${product}/images/${image}`, { method: "DELETE" }),
  optionGroups: (id: string) => request<OptionGroup[]>(`/v1/admin/products/${id}/option-groups`),
  saveOptionGroup: (product: string, id: string | null, data: OptionGroupRequest) => request<OptionGroup>(`/v1/admin/products/${product}/option-groups${id ? `/${id}` : ""}`, json(id ? "PUT" : "POST", data)),
  deleteOptionGroup: (product: string, id: string) => request<void>(`/v1/admin/products/${product}/option-groups/${id}`, { method: "DELETE" }),
  optionValues: (product: string, group: string) => request<OptionValue[]>(`/v1/admin/products/${product}/option-groups/${group}/values`),
  saveOptionValue: (product: string, group: string, id: string | null, data: OptionValueRequest) => request<OptionValue>(`/v1/admin/products/${product}/option-groups/${group}/values${id ? `/${id}` : ""}`, json(id ? "PUT" : "POST", data)),
  deleteOptionValue: (product: string, group: string, id: string) => request<void>(`/v1/admin/products/${product}/option-groups/${group}/values/${id}`, { method: "DELETE" }),
  branchProducts: (branch: string) => request<Page<BranchProduct>>(`/v1/admin/branches/${branch}/products?pageSize=100`),
  saveBranchProduct: (branch: string, product: string, data: BranchProductRequest) => request<BranchProduct>(`/v1/admin/branches/${branch}/products/${product}`, json("PUT", data)),
  addOns: () => request<Page<AddOn>>("/v1/admin/add-ons?pageSize=100"),
  createAddOn: (data: AddOnRequest) => request<AddOn>("/v1/admin/add-ons", json("POST", data)),
  productAddOns: (product: string) => request<ProductAddOn[]>(`/v1/admin/products/${product}/add-ons`),
  saveProductAddOn: (product: string, data: ProductAddOnRequest) => request<ProductAddOn>(`/v1/admin/products/${product}/add-ons`, json("PUT", data)),
  removeProductAddOn: (product: string, addon: string) => request<void>(`/v1/admin/products/${product}/add-ons/${addon}`, { method: "DELETE" }),
  orders: (filters: AdminOrderQuery = {}) => request<AdminOrderPage>(`/v1/admin/orders${query(filters)}`),
  order: (id: string) => request<AdminOrderDetail>(`/v1/admin/orders/${id}`),
  lookupOrderCustomers: (search: string) => request<OrderCustomerLookupResult[]>(`/v1/admin/orders/customer-lookup${query({ search })}`),
  createAssistedOrder: (data: AssistedOrderRequest) => request<AssistedOrderResponse>("/v1/admin/orders/assisted", json("POST", data)),
  transitionOrder: (id: string, status: string, data: TransitionOrderRequest) => request<AdminOrderDetail>(`/v1/admin/orders/${id}/transition${query({ status })}`, json("POST", data)),
  addOrderNote: (id: string, data: AddOrderNoteRequest) => request<AdminOrderDetail["orderNotes"][number]>(`/v1/admin/orders/${id}/notes`, json("POST", data)),
  addOrderAttachment: (id: string, data: AddOrderAttachmentRequest) => request<AdminOrderDetail["attachments"][number]>(`/v1/admin/orders/${id}/attachments`, json("POST", data)),
  editOrder: (id: string, data: EditOrderRequest) => request<AdminOrderDetail>(`/v1/admin/orders/${id}`, json("PUT", data)),
  reassignOrderBranch: (id: string, data: ReassignOrderBranchRequest) => request<AdminOrderDetail>(`/v1/admin/orders/${id}/reassign-branch`, json("POST", data)),
  cancelOrder: (id: string, data: CancelOrderRequest) => request<RefundRecordResponse>(`/v1/admin/orders/${id}/cancel`, json("POST", data)),
  pendingBankTransfers: (page = 1, pageSize = 20) => request<Page<PaymentResponse>>(`/v1/admin/payments/pending-bank-transfers${query({ page, pageSize })}`),
  confirmBankTransfer: (id: string, data: PaymentReviewRequest) => request<PaymentResponse>(`/v1/admin/payments/${id}/confirm`, json("POST", data)),
  rejectBankTransfer: (id: string, data: PaymentReviewRequest) => request<PaymentResponse>(`/v1/admin/payments/${id}/reject`, json("POST", data)),
  availability: async (branchId: string, productIds: string[], date: string, optionValueIds: string[] = []) => {
    const params = new URLSearchParams({ branchId, productIds: productIds.join(","), date });
    if (optionValueIds.length) params.set("optionValueIds", optionValueIds.join(","));
    const response = await fetch(`/api/store/availability?${params}`, { cache: "no-store" });
    if (!response.ok) throw new ApiError("Could not load available production slots.", response.status);
    return response.json() as Promise<StoreAvailability>;
  },
  productionTickets: (filters: { branchId?: string; dueDate?: string; status?: string; page?: number; pageSize?: number } = {}) => request<ProductionTicketPage>(`/v1/admin/production/tickets${query(filters)}`),
  productionAssignees: (branchId: string) => request<ProductionAssignee[]>(`/v1/admin/production/assignees${query({ branchId })}`),
  assignProductionTicket: (id: string, bakerUserId: string | null, decoratorUserId: string | null) => request(`/v1/admin/production/tickets/${id}/assignment`, json("POST", { bakerUserId, decoratorUserId })),
  updateProductionTicket: (id: string, status: string, reason: string | null = null) => request(`/v1/admin/production/tickets/${id}/status`, json("PUT", { status, reason })),
  setProductionUrgency: (id: string, isUrgent: boolean) => request(`/v1/admin/production/tickets/${id}/urgency`, json("PUT", { isUrgent })),
  dailyBakeSheet: (branchId: string, date: string) => request<DailyBakeSheetLine[]>(`/v1/admin/production/sheet${query({ branchId, date })}`),
  productionCapacity: (branchId: string, date: string) => request<ProductionCapacity>(`/v1/admin/production/capacity${query({ branchId, date })}`),
  collectionQueue: (branchId?: string, date?: string) => request<CollectionQueuePage>(`/v1/admin/collection/queue${query({ branchId, date, pageSize: 100 })}`),
  collectionChecklist: (orderId: string) => request<CollectionChecklist>(`/v1/admin/collection/orders/${orderId}/checklist`),
  submitCollectionCheck: (orderId: string, body: CollectionCheckRequest) => request(`/v1/admin/collection/orders/${orderId}/check`, json("POST", body)),
  printCollectionSlip: (orderId: string, format: "A5" | "Thermal") => request<CollectionSlip>(`/v1/admin/collection/orders/${orderId}/slip/print${query({ format })}`, { method: "POST" }),
  collectionSignOut: (orderId: string) => request<CollectionSignOut>(`/v1/admin/collection/orders/${orderId}/sign-out`, { method: "POST" }),
  releasePickup: (orderId: string, verificationValue: string) => request(`/v1/admin/collection/orders/${orderId}/pickup-release`, json("POST", { verificationValue })),
  logisticsOrders: (branchId?: string, date?: string, fulfilmentType?: string) => request<LogisticsOrdersPage>(`/v1/admin/logistics/orders${query({ branchId, date, fulfilmentType, pageSize: 100 })}`),
  logisticsRiders: (branchId: string) => request<Rider[]>(`/v1/admin/logistics/riders${query({ branchId })}`),
  assignDelivery: (orderId: string, riderUserId: string) => request<DeliveryResponse>("/v1/admin/logistics/deliveries/assign", json("POST", { orderId, riderUserId })),
  assignDeliveryZoneBatch: (branchId: string, zoneId: string, date: string, riderUserId: string) => request<DeliveryResponse[]>("/v1/admin/logistics/deliveries/assign/by-zone", json("POST", { branchId, zoneId, date, riderUserId })),
  rescheduleDelivery: (deliveryId: string, etaAtUtc: string, reason: string) => request<DeliveryResponse>(`/v1/admin/logistics/deliveries/${deliveryId}/reschedule`, json("POST", { etaAtUtc, reason })),
  deliveryStatus: (orderId: string) => request<DeliveryStatusCheck>(`/v1/admin/logistics/orders/${orderId}/status`),
  riderDeliveries: (date?: string) => request<RiderDeliveryPage>(`/v1/rider/deliveries${query({ date, pageSize: 100 })}`),
  startRiderDelivery: (deliveryId: string) => request<DeliveryResponse>(`/v1/rider/deliveries/${deliveryId}/out`, { method: "POST" }),
  deliverRiderDelivery: (deliveryId: string, body: { otp?: string | null; photoUrl?: string | null }) => request<DeliveryResponse>(`/v1/rider/deliveries/${deliveryId}/delivered`, json("POST", body)),
  failRiderDelivery: (deliveryId: string, reason: string) => request<DeliveryResponse>(`/v1/rider/deliveries/${deliveryId}/failed`, json("POST", { reason })),
  uploadRiderProofPhoto: (deliveryId: string, file: File) => { const body = new FormData(); body.append("file", file); return request<{ photoUrl: string }>(`/v1/rider/deliveries/${deliveryId}/proof-photo`, { method: "POST", body }); },
  notificationTemplates: () => request<NotificationTemplate[]>("/v1/admin/notifications/templates"),
  saveNotificationTemplate: (id: string | null, body: NotificationTemplateRequest) => request<NotificationTemplate>(id ? `/v1/admin/notifications/templates/${id}` : "/v1/admin/notifications/templates", json(id ? "PUT" : "POST", body)),
  previewNotification: (body: { subjectTemplate: string; bodyTemplate: string; values: Record<string, string | null> }) => request<{ subject: string; body: string }>("/v1/admin/notifications/preview", json("POST", body)),
  testNotification: (body: { templateId: string; recipient: string; recipientName: string; values: Record<string, string | null> }) => request<{ id: string }>("/v1/admin/notifications/test-send", json("POST", body)),
  notificationLogs: (filters: { status?: string; channel?: string; page?: number } = {}) => request<{ items: NotificationLog[]; total: number; page: number; pageSize: number }>(`/v1/admin/notifications/logs${query({ page: 1, pageSize: 50, ...filters })}`),
  retryNotification: (id: string) => request<void>(`/v1/admin/notifications/logs/${id}/retry`, { method: "POST" }),
  notificationChannels: () => request<NotificationChannelFlags>("/v1/admin/notifications/channels"),
  saveNotificationChannels: (body: NotificationChannelFlags) => request<void>("/v1/admin/notifications/channels", json("PUT", body)),
  staffNotificationPreferences: () => request<StaffNotificationPreferences>("/v1/admin/notifications/staff-preferences"),
  saveStaffNotificationPreferences: (body: StaffNotificationPreferences) => request<StaffNotificationPreferences>("/v1/admin/notifications/staff-preferences", json("PUT", body)),
};

export type NotificationTemplate = { id: string; eventKey: string; channel: string; subjectTemplate: string; bodyTemplate: string; isActive: boolean };
export type NotificationTemplateRequest = Omit<NotificationTemplate, "id">;
export type NotificationLog = { id: string; eventKey: string; channel: string; recipient: string; recipientName: string; subject: string; status: string; attemptCount: number; maxAttempts: number; nextAttemptAtUtc: string | null; sentAtUtc: string | null; failureReason: string | null; lastError: string | null };
export type NotificationChannelFlags = { smsEnabled: boolean; whatsAppEnabled: boolean };
export type StaffNotificationPreferences = { emailEnabled: boolean; smsEnabled: boolean; whatsAppEnabled: boolean; inAppEnabled: boolean };
