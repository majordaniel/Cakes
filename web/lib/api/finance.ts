import { ApiError } from "@/lib/api/admin";

export type FinancePage<T> = { items: T[]; page: number; pageSize: number; totalCount: number; totalPages?: number };
export type RefundRow = { id: string; orderId: string; paymentId?: string | null; amount: number; currency: string; reason: string; destination: string; status: string; createdAt: string; executionReference?: string | null; failureReason?: string | null };
export type ExpenseCategory = { id: string; name: string; code: string; isActive: boolean };
export type ExpenseRow = { id: string; branchId: string; expenseCategoryId: string; categoryName: string; amount: number; expenseDate: string; vendor: string; description?: string | null; receiptUrl?: string | null; receiptFileName?: string | null; status: string; decisionNote?: string | null };
export type CashUpRow = { id: string; branchId: string; businessDate: string; expectedCash: number; countedAmount: number; variance: number; currency: string; status: string; closedAtUtc: string; approvedAtUtc?: string | null; approvalNote?: string | null };
export type LedgerRow = { id: string; entryDate: string; branchId?: string | null; accountCode: string; accountName: string; debit: number; credit: number; currency: string; sourceType: string; sourceId: string; memo: string; orderNumber?: string | null; paymentReference?: string | null; refundReason?: string | null; expenseId?: string | null };
export type ReconRow = { id: string; date: string; amount: number; currency: string; reference: string; description: string; status: string; kind: string; paymentId?: string | null; ledgerEntryId?: string | null };
export type ReconSuggestion = { targetId: string; targetType: string; date: string; amount: number; currency: string; reference: string; dateDistanceDays: number; referenceMatch: boolean };
export type TaxSummary = { from: string; to: string; taxEnabled: boolean; configuredRate: number; pricesIncludeTax: boolean; taxCollected: number; currency: string; branches: { branchId?: string | null; taxCollected: number; currency: string }[] };
export type Outstanding = { totalOutstanding: number; currency: string; buckets: Record<string, number>; orders: { orderId: string; orderNumber: string; customer: string; branchId: string; orderedDate: string; ageDays: number; balanceDue: number; currency: string; ageBucket: string }[] };
export type PeriodRow = { id: string; startDate: string; endDate: string; isLocked: boolean; closedByUserId?: string | null; closedAtUtc?: string | null; reopenedByUserId?: string | null; reopenedAtUtc?: string | null; reopenReason?: string | null };

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(`/api/auth/admin${path}`, { ...init, cache: "no-store", headers: { ...(init.body instanceof FormData ? {} : { "content-type": "application/json" }), ...init.headers } });
  if (!response.ok) { const data = await response.json().catch(() => null) as { message?: string; title?: string } | null; throw new ApiError(data?.message ?? data?.title ?? `Request failed (${response.status})`, response.status); }
  if (response.status === 204) return undefined as T;
  const contentType = response.headers.get("content-type") ?? "";
  if (contentType.includes("text/csv") || contentType.includes("spreadsheet")) return await response.blob() as T;
  return response.json() as Promise<T>;
}
const json = (method: string, body: unknown): RequestInit => ({ method, body: JSON.stringify(body) });
const qs = (values: Record<string, string | number | undefined>) => { const p = new URLSearchParams(); for (const [k,v] of Object.entries(values)) if (v !== undefined && v !== "") p.set(k, String(v)); return p.size ? `?${p}` : ""; };
export const financeApi = {
  refunds: (status?: string) => request<FinancePage<RefundRow>>(`/v1/admin/refunds${qs({ status, page: 1, pageSize: 100 })}`),
  requestRefund: (body: { orderId: string; paymentId?: string | null; amount: number; reason: string; destination: string }) => request<RefundRow>("/v1/admin/refunds", { ...json("POST", body), headers: { "Idempotency-Key": crypto.randomUUID() } }),
  approveRefund: (id: string, note: string) => request<RefundRow>(`/v1/admin/refunds/${id}/approve`, { ...json("POST", { note }), headers: { "Idempotency-Key": crypto.randomUUID() } }),
  rejectRefund: (id: string, note: string) => request<RefundRow>(`/v1/admin/refunds/${id}/reject`, { ...json("POST", { note }), headers: { "Idempotency-Key": crypto.randomUUID() } }),
  executeRefund: (id: string, method: string, reference?: string) => request<RefundRow>(`/v1/admin/refunds/${id}/execute`, { ...json("POST", { method, reference }), headers: { "Idempotency-Key": crypto.randomUUID() } }),
  retryRefund: (id: string, method: string, reference?: string) => request<RefundRow>(`/v1/admin/refunds/${id}/retry`, { ...json("POST", { method, reference }), headers: { "Idempotency-Key": crypto.randomUUID() } }),
  expenses: (filters: Record<string, string | number | undefined> = {}) => request<FinancePage<ExpenseRow>>(`/v1/admin/expenses${qs({ page: 1, pageSize: 100, ...filters })}`),
  expenseCategories: () => request<ExpenseCategory[]>("/v1/admin/expenses/categories"),
  createExpense: (body: { branchId: string; expenseCategoryId: string; amount: number; expenseDate: string; vendor: string; description?: string; paidFrom: string }) => request<ExpenseRow>("/v1/admin/expenses", json("POST", body)),
  uploadExpenseReceipt: (id: string, file: File) => { const data = new FormData(); data.append("file", file); return request<ExpenseRow>(`/v1/admin/expenses/${id}/receipt`, { method: "POST", body: data }); },
  decideExpense: (id: string, approve: boolean, note: string) => request<ExpenseRow>(`/v1/admin/expenses/${id}/${approve ? "approve" : "reject"}`, json("POST", { note })),
  cashUps: (filters: Record<string, string | undefined> = {}) => request<FinancePage<CashUpRow>>(`/v1/admin/cash-ups${qs({ page: 1, pageSize: 100, ...filters })}`),
  closeCashUp: (body: { branchId: string; businessDate: string; countedAmount: number }) => request<CashUpRow>("/v1/admin/cash-ups", json("POST", body)),
  approveCashUp: (id: string, note: string) => request<CashUpRow>(`/v1/admin/cash-ups/${id}/approve`, json("POST", { note })),
  ledger: (filters: Record<string, string | number | undefined> = {}) => request<FinancePage<LedgerRow>>(`/v1/admin/ledger${qs({ page: 1, pageSize: 100, ...filters })}`),
  reconciliation: (filters: Record<string, string | undefined> = {}) => request<FinancePage<ReconRow>>(`/v1/admin/reconciliation${qs({ page: 1, pageSize: 100, ...filters })}`),
  importStatement: (kind: string, file: File) => { const data = new FormData(); data.append("kind", kind); data.append("file", file); return request<{ importId: string; count: number }>("/v1/admin/reconciliation/imports", { method: "POST", body: data }); },
  suggestions: (id: string) => request<ReconSuggestion[]>(`/v1/admin/reconciliation/${id}/suggestions`),
  match: (id: string, targetId: string) => request<void>(`/v1/admin/reconciliation/${id}/match`, json("POST", { targetId })),
  unmatch: (id: string) => request<void>(`/v1/admin/reconciliation/${id}/match`, { method: "DELETE" }),
  tax: (from: string, to: string, branchId?: string) => request<TaxSummary>(`/v1/admin/reports/finance/tax${qs({ from, to, branchId })}`),
  outstanding: (asOf?: string, branchId?: string) => request<Outstanding>(`/v1/admin/reports/finance/outstanding${qs({ asOf, branchId })}`),
  periods: () => request<PeriodRow[]>("/v1/admin/finance-periods"),
  closePeriod: (startDate: string, endDate: string) => request<PeriodRow>("/v1/admin/finance-periods/close", json("POST", { startDate, endDate })),
  reopenPeriod: (id: string, reason: string) => request<PeriodRow>(`/v1/admin/finance-periods/${id}/reopen`, json("POST", { reason })),
};
