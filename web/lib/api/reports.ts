export type ReportType = "sales" | "orders" | "production" | "collection-logistics" | "finance" | "customers" | "inventory";
export type ReportRow = { key: string; label?: string | null; value: number; count: number; branchId?: string | null; entityId?: string | null; secondaryValue?: number | null; detail?: string | null };
export type ReportResult = { reportType: ReportType; from: string; to: string; branchId?: string | null; summary: Record<string, number>; items: ReportRow[]; page: number; pageSize: number; totalCount: number; message?: string | null };
export type SavedReport = { id: string; reportType: ReportType; from: string; to: string; branchId?: string | null; groupBy?: string | null; metric?: string | null; format: string; email: string; deliverAtUtc: string; status: string; lastError?: string | null; sentAtUtc?: string | null };
export type ReportQuery = { from: string; to: string; branchId?: string; metric?: string; page?: number; pageSize?: number };

function query(values: Record<string, string | number | undefined>) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== "") params.set(key, String(value));
  return params.size ? `?${params}` : "";
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/auth/admin/v1/admin/reports${path}`, { ...init, cache: "no-store", headers: { ...(init?.body ? { "content-type": "application/json" } : {}), ...init?.headers } });
  if (!response.ok) {
    const payload = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new Error(payload?.message ?? payload?.title ?? `Report request failed (${response.status})`);
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}

export const reportsApi = {
  report: (type: ReportType, filters: ReportQuery) => request<ReportResult>(`/${type}${query({ ...filters, page: filters.page ?? 1, pageSize: filters.pageSize ?? 50 })}`),
  saved: () => request<SavedReport[]>("/saved"),
  createSaved: (body: { reportType: ReportType; from: string; to: string; branchId?: string; groupBy?: string; metric?: string; format: "csv" | "xlsx" | "pdf"; email: string; deliverAtUtc: string }) => request<SavedReport>("/saved", { method: "POST", body: JSON.stringify(body) }),
  cancelSaved: (id: string) => request<void>(`/saved/${encodeURIComponent(id)}`, { method: "DELETE" }),
  async export(type: ReportType, filters: ReportQuery, format: "csv" | "xlsx" | "pdf") {
    const response = await fetch(`/api/auth/admin/v1/admin/reports/${type}/export${query({ ...filters, format })}`, { cache: "no-store" });
    if (!response.ok) throw new Error(`Report export failed (${response.status})`);
    return response.blob();
  },
};

export const REPORT_METRICS: Record<Exclude<ReportType, "inventory">, { label: string; value: string }[]> = {
  sales: [{ label: "By day", value: "day" }, { label: "By week", value: "week" }, { label: "By month", value: "month" }, { label: "By branch", value: "branch" }, { label: "By category", value: "category" }, { label: "By product", value: "product" }, { label: "By channel", value: "channel" }, { label: "Payment method", value: "payment-method" }, { label: "Average order value", value: "average-order-value" }, { label: "Top products", value: "top-products" }, { label: "Top customers", value: "top-customers" }],
  orders: [{ label: "Pipeline by status", value: "pipeline" }, { label: "Lead-time adherence", value: "lead-time-adherence" }, { label: "Cancellations", value: "cancellations" }, { label: "Refunds", value: "refunds" }, { label: "Late orders", value: "late" }],
  production: [{ label: "Throughput", value: "throughput" }, { label: "Remakes and reasons", value: "remakes" }, { label: "Capacity use", value: "capacity" }],
  "collection-logistics": [{ label: "Sign-out accuracy", value: "collection-accuracy" }, { label: "Delivery success", value: "delivery-success" }, { label: "Rider performance", value: "rider-performance" }, { label: "Delivery times", value: "delivery-times" }],
  finance: [{ label: "Revenue versus expenses", value: "pnl" }, { label: "Tax", value: "tax" }, { label: "Outstanding balances", value: "outstanding" }, { label: "Cash-up variance", value: "cash-up-variance" }, { label: "Refunds", value: "refunds" }],
  customers: [{ label: "New versus returning", value: "new-returning" }, { label: "Retention", value: "retention" }, { label: "Lifetime value", value: "lifetime-value" }],
};
