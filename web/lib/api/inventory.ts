import { ApiError } from "@/lib/api/admin";

export type Supplier = { id: string; name: string; contactName?: string | null; email?: string | null; phone?: string | null; address?: string | null; isActive: boolean };
export type Ingredient = { id: string; name: string; unit: string; reorderLevel: number; costPerUnit: number; currency: string; isActive: boolean };
export type Stock = { branchId: string; ingredientId: string; ingredientName: string; unit: string; quantity: number; reorderLevel: number; costValue: number };
export type PurchaseOrderLine = { id: string; ingredientId: string; quantityOrdered: number; quantityReceived: number; unitCost: number };
export type PurchaseOrder = { id: string; branchId: string; supplierId: string; number: string; status: string; orderedDate: string; expectedDate?: string | null; receivedDate?: string | null; note?: string | null; lines: PurchaseOrderLine[] };
export type Transfer = { id: string; fromBranchId: string; toBranchId: string; status: string; createdAtUtc: string; sentAtUtc?: string | null; receivedAtUtc?: string | null; discrepancyNote?: string | null; lines: { id: string; ingredientId: string; quantitySent: number; quantityReceived?: number | null }[] };
export type Wastage = { id: string; branchId: string; ingredientId: string; quantity: number; reason: string; wastedOn: string };
export type StockCount = { id: string; branchId: string; countDate: string; status: string; note?: string | null; lines: { id: string; ingredientId: string; expectedQuantity: number; countedQuantity: number; variance: number }[] };
export type Recipe = { id: string; productId?: string | null; optionValueId?: string | null; name: string; productionUnits: number; isActive: boolean; lines: { id: string; ingredientId: string; quantityPerProductionUnit: number }[] };
export type RecipeCost = { productId: string; ingredientCost: number; productPrice: number; marginAmount: number; marginPercent: number };
export type Movement = { id: string; branchId: string; ingredientId: string; type: string; quantity: number; reference: string; note?: string | null; movedAtUtc: string };

const query = (values: Record<string, string | undefined>) => {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value) params.set(key, value);
  return params.size ? `?${params}` : "";
};
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/auth/admin/v1/admin/inventory${path}`, { ...init, cache: "no-store", headers: { ...(init?.body ? { "content-type": "application/json" } : {}), ...init?.headers } });
  if (!response.ok) {
    const payload = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new ApiError(payload?.message ?? payload?.title ?? `Inventory request failed (${response.status})`, response.status);
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}
const post = (body: unknown): RequestInit => ({ method: "POST", body: JSON.stringify(body) });
const put = (body: unknown): RequestInit => ({ method: "PUT", body: JSON.stringify(body) });

export const inventoryApi = {
  suppliers: () => request<Supplier[]>("/suppliers"), saveSupplier: (id: string | null, value: Omit<Supplier, "id" | "isActive">) => request<Supplier>(`/suppliers${id ? `/${id}` : ""}`, id ? put(value) : post(value)),
  ingredients: () => request<Ingredient[]>("/ingredients"), saveIngredient: (id: string | null, value: Omit<Ingredient, "id" | "isActive">) => request<Ingredient>(`/ingredients${id ? `/${id}` : ""}`, id ? put(value) : post(value)),
  setIngredientActive: (id: string, isActive: boolean) => request<void>(`/ingredients/${id}/active`, put({ isActive })),
  stock: (branchId?: string) => request<Stock[]>(`/stock${query({ branchId })}`), adjust: (body: { branchId: string; ingredientId: string; quantityDelta: number; reason: string }) => request<Stock>("/stock/adjustments", post(body)),
  lowStock: (branchId?: string) => request<Stock[]>(`/stock/low${query({ branchId })}`), movements: (branchId?: string, ingredientId?: string) => request<Movement[]>(`/movements${query({ branchId, ingredientId })}`),
  purchaseOrders: (branchId?: string) => request<PurchaseOrder[]>(`/purchase-orders${query({ branchId })}`), createPurchaseOrder: (body: unknown) => request<PurchaseOrder>("/purchase-orders", post(body)), receivePurchaseOrder: (id: string, body: unknown) => request<PurchaseOrder>(`/purchase-orders/${id}/receive`, post(body)),
  transfers: (branchId?: string) => request<Transfer[]>(`/transfers${query({ branchId })}`), createTransfer: (body: unknown) => request<Transfer>("/transfers", post(body)), sendTransfer: (id: string) => request<Transfer>(`/transfers/${id}/send`, { method: "POST" }), receiveTransfer: (id: string, body: unknown) => request<Transfer>(`/transfers/${id}/receive`, post(body)),
  wastage: (branchId?: string) => request<Wastage[]>(`/wastage${query({ branchId })}`), createWastage: (body: unknown) => request<Wastage>("/wastage", post(body)),
  counts: (branchId?: string) => request<StockCount[]>(`/counts${query({ branchId })}`), createCount: (body: unknown) => request<StockCount>("/counts", post(body)), approveCount: (id: string) => request<StockCount>(`/counts/${id}/approve`, { method: "POST" }),
  recipes: () => request<Recipe[]>("/recipes"), saveRecipe: (id: string | null, body: unknown) => request<Recipe>(`/recipes${id ? `/${id}` : ""}`, id ? put(body) : post(body)), productCosts: () => request<RecipeCost[]>("/product-costs"),
};
