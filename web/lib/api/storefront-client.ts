import type { paths } from "@/lib/api/generated/schema";
import type {
  StoreBranchOption,
  StoreDeliveryQuote,
  StoreDeliveryQuoteRequest,
  StorePriceQuote,
  StorePriceQuoteRequest,
} from "@/lib/api/storefront";
import type { BankInstructions, Cart, CartContextInput, CartItemInput, CartItem, Availability, OrderCreated, PaymentInitiation } from "@/lib/api/checkout";
import { StoreRequestError } from "@/lib/api/checkout";
import type { CustomerAddress, CustomerCancellationQuote, CustomerDashboard, CustomerNotification, CustomerOrderActionResponse, CustomerOrderDetail, CustomerOrderDocuments, CustomerOrderList, CustomerPaymentAction, CustomerPreferences, CustomerProfile, CustomerReview, CustomerSpecialDate, CustomerSupportTicket, CustomerTransactions, CustomerWallet, HubAccount, HubTenant, PublicOrderTracking } from "@/lib/api/customer-orders";

type BranchQuery = NonNullable<paths["/api/v1/store/branches/options"]["get"]["parameters"]["query"]>;

async function post<T>(path: string, body: unknown): Promise<T> {
  const response = await fetch(`/api/store${path}`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(body),
    cache: "no-store",
  });
  if (!response.ok) {
    const payload = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(payload?.message ?? payload?.title ?? `Store request failed (${response.status})`);
  }
  return response.json() as Promise<T>;
}

async function get<T>(path: string): Promise<T> {
  const response = await fetch(`/api/store${path}`, { cache: "no-store" });
  if (!response.ok) {
    const payload = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(payload?.message ?? payload?.title ?? `Store request failed (${response.status})`);
  }
  return response.json() as Promise<T>;
}

async function storeRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(`/api/store${path}`, { ...init, cache: "no-store" });
  const payload = response.status === 204 ? null : await response.json().catch(() => null) as unknown;
  if (!response.ok) {
    const errorPayload = payload as { code?: string; message?: string; title?: string } | null;
    throw new StoreRequestError(errorPayload?.message ?? errorPayload?.title ?? `Store request failed (${response.status})`, response.status, errorPayload?.code, payload);
  }
  return payload as T;
}

function jsonRequest(method: string, body?: unknown, idempotencyKey?: string): RequestInit {
  return { method, headers: { ...(body === undefined ? {} : { "content-type": "application/json" }), ...(idempotencyKey ? { "Idempotency-Key": idempotencyKey } : {}) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }) };
}

function queryString(values: BranchQuery) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== null && value !== "") params.set(key, String(value));
  return params.toString();
}

export const storefrontClient = {
  quotePrice: (slug: string, body: StorePriceQuoteRequest) =>
    post<StorePriceQuote>(`/products/${encodeURIComponent(slug)}/price-quote`, body),
  branchOptions: (params: BranchQuery) => get<StoreBranchOption[]>(`/branches/options?${queryString(params)}`),
  quoteDelivery: (body: StoreDeliveryQuoteRequest) => post<StoreDeliveryQuote>("/delivery/quote", body),
  getCart: () => storeRequest<Cart>("/cart"),
  addCartItem: (body: CartItemInput) => storeRequest<Cart>("/cart", jsonRequest("POST", body)),
  updateCartContext: (body: CartContextInput) => storeRequest<Cart>("/cart", jsonRequest("PUT", body)),
  updateCartItem: (itemId: string, body: Pick<CartItem, "optionValueIds" | "addOnIds" | "messageOnCake" | "referenceImageUrl" | "quantity">) =>
    storeRequest<Cart>(`/cart/items/${encodeURIComponent(itemId)}`, jsonRequest("PUT", body)),
  removeCartItem: (itemId: string) => storeRequest<Cart>(`/cart/items/${encodeURIComponent(itemId)}`, jsonRequest("DELETE")),
  applyCoupon: (code: string) => storeRequest<Cart>("/cart/coupon", jsonRequest("POST", { code })),
  removeCoupon: () => storeRequest<Cart>("/cart/coupon", { method: "DELETE" }),
  mergeCart: (keepCart?: "visitor" | "customer") => storeRequest<Cart>("/cart/merge", jsonRequest("POST", keepCart ? { keepCart } : {})),
  availability: (params: { branchId: string; productIds: string[]; date?: string; optionValueIds?: string[] }) => {
    const query = new URLSearchParams({ branchId: params.branchId, productIds: params.productIds.join(",") });
    if (params.date) query.set("date", params.date);
    if (params.optionValueIds?.length) query.set("optionValueIds", params.optionValueIds.join(","));
    return storeRequest<Availability>(`/availability?${query.toString()}`);
  },
  createOrder: (body: { requestedDate: string; timeSlotId: string; recipientName?: string; recipientPhone?: string; notes?: string }, idempotencyKey: string) =>
    storeRequest<OrderCreated>("/checkout", jsonRequest("POST", body, idempotencyKey)),
  initiatePayment: (body: { orderId: string; provider: string; amount?: number }, idempotencyKey: string) =>
    storeRequest<PaymentInitiation>("/payments/initiate", jsonRequest("POST", body, idempotencyKey)),
  bankTransferInstructions: (orderId: string) => storeRequest<BankInstructions>(`/payments/bank-transfer/instructions?orderId=${encodeURIComponent(orderId)}`),
  uploadBankProof: (body: { orderId: string; amount: number; reference?: string; file: File }, idempotencyKey: string) => {
    const form = new FormData();
    form.set("orderId", body.orderId); form.set("amount", String(body.amount));
    if (body.reference) form.set("reference", body.reference);
    form.set("file", body.file);
    return storeRequest<unknown>("/payments/bank-transfer/proof", { method: "POST", headers: { "Idempotency-Key": idempotencyKey }, body: form });
  },
  customerDashboard: () => storeRequest<CustomerDashboard>("/me/dashboard"),
  customerProfile: () => storeRequest<CustomerProfile>("/me/profile"),
  updateCustomerProfile: (body: { fullName: string; marketingConsent: boolean }) => storeRequest<CustomerProfile>("/me/profile", jsonRequest("PUT", body)),
  changeCustomerPassword: (body: { currentPassword: string; newPassword: string }) => storeRequest<CustomerProfile>("/me/change-password", jsonRequest("POST", body)),
  verifyCustomerContact: (type: "email" | "phone", value: string, code: string) => storeRequest<CustomerProfile>(`/me/verify-${type}`, jsonRequest("POST", { value, code })),
  requestTwoFactorCode: () => storeRequest<CustomerProfile>("/me/security/two-factor/code", jsonRequest("POST", {})),
  setTwoFactor: (body: { enabled: boolean; code?: string; password?: string }) => storeRequest<CustomerProfile>("/me/security/two-factor", jsonRequest("PUT", body)),
  customerAddresses: () => storeRequest<CustomerAddress[]>("/me/addresses"),
  createCustomerAddress: (body: Omit<CustomerAddress, "id">) => storeRequest<CustomerAddress>("/me/addresses", jsonRequest("POST", body)),
  updateCustomerAddress: (id: string, body: Omit<CustomerAddress, "id">) => storeRequest<CustomerAddress>(`/me/addresses/${encodeURIComponent(id)}`, jsonRequest("PUT", body)),
  deleteCustomerAddress: (id: string) => storeRequest<void>(`/me/addresses/${encodeURIComponent(id)}`, { method: "DELETE" }),
  createSpecialDate: (body: Omit<CustomerSpecialDate, "id">) => storeRequest<CustomerSpecialDate>("/me/special-dates", jsonRequest("POST", body)),
  updateSpecialDate: (id: string, body: Omit<CustomerSpecialDate, "id">) => storeRequest<CustomerSpecialDate>(`/me/special-dates/${encodeURIComponent(id)}`, jsonRequest("PUT", body)),
  deleteSpecialDate: (id: string) => storeRequest<void>(`/me/special-dates/${encodeURIComponent(id)}`, { method: "DELETE" }),
  customerReviews: () => storeRequest<CustomerReview[]>("/me/reviews"),
  customerSupportTickets: () => storeRequest<CustomerSupportTicket[]>("/me/support-tickets"),
  createSupportTicket: (body: { orderId?: string | null; subject: string; message: string }) => storeRequest<CustomerSupportTicket>("/me/support-tickets", jsonRequest("POST", body)),
  replyToSupportTicket: (id: string, message: string) => storeRequest<CustomerSupportTicket>(`/me/support-tickets/${encodeURIComponent(id)}/messages`, jsonRequest("POST", { message })),
  customerNotifications: () => storeRequest<CustomerNotification[]>("/me/notifications"),
  markCustomerNotificationRead: (id: string) => storeRequest<void>(`/me/notifications/${encodeURIComponent(id)}/read`, jsonRequest("POST", {})),
  customerPreferences: () => storeRequest<CustomerPreferences>("/me/preferences"),
  updateCustomerPreferences: (body: CustomerPreferences) => storeRequest<CustomerPreferences>("/me/preferences", jsonRequest("PUT", body)),
  customerExport: () => storeRequest<unknown>("/me/export"),
  leaveCustomerBusiness: () => storeRequest<{ status: string; dataPolicy: string }>("/me/leave", jsonRequest("POST", {})),
  customerSpecialDates: () => storeRequest<CustomerSpecialDate[]>("/me/special-dates"),
  customerTransactions: (params: { type?: string; status?: string; from?: string; to?: string; orderId?: string; page?: number; pageSize?: number } = {}) => {
    const query = new URLSearchParams(); for (const [key, value] of Object.entries(params)) if (value !== undefined && value !== "") query.set(key, String(value));
    return storeRequest<CustomerTransactions>(`/me/transactions?${query.toString()}`);
  },
  customerTransactionDetail: (id: string) => storeRequest<unknown>(`/me/transactions/${encodeURIComponent(id)}`),
  customerWallet: () => storeRequest<CustomerWallet>("/me/wallet"),
  topUpWallet: (provider: string, amount: number) => storeRequest<{ payment: { paymentUrl?: string | null } }>("/me/wallet/top-up", jsonRequest("POST", { provider, amount }, crypto.randomUUID())),
  createCustomerReview: (body: { orderId: string; productId: string; rating: number; comment: string; title?: string }) => storeRequest<unknown>("/me/reviews", jsonRequest("POST", body, crypto.randomUUID())),
  customerTransactionReceipt: async (id: string) => {
    const response = await fetch(`/api/store/me/transactions/${encodeURIComponent(id)}/receipt`, { cache: "no-store" });
    if (!response.ok) throw new Error("Receipt download failed.");
    return response.blob();
  },
  customerOrderDocuments: (id: string) => storeRequest<CustomerOrderDocuments>(`/payments/orders/${encodeURIComponent(id)}/documents`),
  payCustomerOrder: (id: string, body: { method: "Gateway" | "BankTransfer" | "Wallet"; provider?: string; amount?: number }) =>
    storeRequest<CustomerPaymentAction>(`/me/orders/${encodeURIComponent(id)}/pay`, jsonRequest("POST", body, crypto.randomUUID())),
  uploadCustomerPaymentProof: (paymentId: string, file: File, reference?: string) => {
    const form = new FormData(); form.set("file", file); if (reference) form.set("reference", reference);
    return storeRequest<unknown>(`/me/payments/${encodeURIComponent(paymentId)}/proof`, { method: "POST", headers: { "Idempotency-Key": crypto.randomUUID() }, body: form });
  },
  confirmCustomerReceipt: (id: string) => storeRequest<unknown>(`/me/orders/${encodeURIComponent(id)}/confirm-receipt`, jsonRequest("POST", {})),
  reportCustomerIssue: (id: string, body: { type: string; description: string; photos?: string[] }) => storeRequest<unknown>(`/me/orders/${encodeURIComponent(id)}/report-issue`, jsonRequest("POST", body, crypto.randomUUID())),
  uploadCustomerIssuePhotos: (id: string, files: File[]) => { const form = new FormData(); files.forEach(file => form.append("files", file)); return storeRequest<{ photos: string[] }>(`/me/orders/${encodeURIComponent(id)}/issue-photos`, { method: "POST", body: form }); },
  reorderCustomerOrder: (id: string) => storeRequest<{ cartId?: string; changedItems?: string[] }>(`/me/orders/${encodeURIComponent(id)}/reorder`, jsonRequest("POST", {}, crypto.randomUUID())),
  customerOrders: (params: { status?: string; from?: string; to?: string; q?: string; fulfilmentType?: string; page?: number; pageSize?: number } = {}) => {
    const query = new URLSearchParams();
    for (const [key, value] of Object.entries(params)) if (value !== undefined && value !== "") query.set(key, String(value));
    return storeRequest<CustomerOrderList>(`/me/orders?${query.toString()}`);
  },
  customerOrder: (id: string) => storeRequest<CustomerOrderDetail>(`/me/orders/${encodeURIComponent(id)}`),
  customerCancellationQuote: (id: string) => storeRequest<CustomerCancellationQuote>(`/me/orders/${encodeURIComponent(id)}/cancellation-quote`),
  cancelCustomerOrder: (id: string, reason: string) => storeRequest<CustomerOrderActionResponse>(`/me/orders/${encodeURIComponent(id)}/cancel`, jsonRequest("POST", { reason }, crypto.randomUUID())),
  requestCustomerCancellation: (id: string, reason: string) => storeRequest<CustomerOrderActionResponse>(`/me/orders/${encodeURIComponent(id)}/cancellation-request`, jsonRequest("POST", { reason }, crypto.randomUUID())),
  requestCustomerOrderChange: (id: string, details: string) => storeRequest<CustomerOrderActionResponse>(`/me/orders/${encodeURIComponent(id)}/change-request`, jsonRequest("POST", { details }, crypto.randomUUID())),
  trackOrder: (orderNumber: string, contact: string) => {
    const query = new URLSearchParams({ orderNumber, contact });
    return storeRequest<PublicOrderTracking>(`/orders/track?${query.toString()}`);
  },
};

async function hubRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(`/api/hub${path}`, { ...init, cache: "no-store", headers: { ...(init.body ? { "content-type": "application/json" } : {}), ...init.headers } });
  const payload = response.status === 204 ? null : await response.json().catch(() => null);
  if (!response.ok) { const value = payload as { message?: string; code?: string } | null; throw new StoreRequestError(value?.message ?? value?.code ?? `Hub request failed (${response.status})`, response.status, value?.code, payload); }
  return payload as T;
}

export const hubClient = {
  tenants: () => hubRequest<HubTenant[]>("/me/tenants"),
  issueSsoCode: (tenantId: string) => hubRequest<{ code: string; expiresAt: string; redirectUrl?: string | null }>(`/me/tenants/${encodeURIComponent(tenantId)}/sso-code`, jsonRequest("POST", {})),
  account: () => hubRequest<HubAccount>("/me/account"),
  updateAccount: (body: { fullName: string; email?: string | null; phone?: string | null; newPassword?: string | null; twoFactorEnabled?: boolean | null }) => hubRequest<void>("/me/account", jsonRequest("PUT", body)),
  requestContactCode: (type: "email" | "phone") => hubRequest<{ message: string; developmentCode?: string | null }>(`/me/account/${type}-verification`, jsonRequest("POST", {})),
  verifyContact: (type: "email" | "phone", code: string) => hubRequest<void>(`/me/account/verify-${type}`, jsonRequest("POST", { code })),
  deleteAccount: () => hubRequest<void>("/me/account", { method: "DELETE" }),
};
