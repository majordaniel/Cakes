export type PlatformDashboard = {
  activeTenants: number;
  suspendedTenants: number;
  databaseReachable: boolean;
  apiVersion: string;
};

export type PlatformTenant = {
  id: string;
  name: string;
  slug: string;
  status: string;
  timeZone: string;
  currency: string;
  primaryHost: string | null;
};

export type PlatformDomain = {
  id: string;
  tenantId: string;
  tenantName: string;
  host: string;
  isPrimary: boolean;
  isVerified: boolean;
  sslStatus: string;
  verificationMethod: string;
  verificationToken: string | null;
  verifiedAt: string | null;
};
export type PlatformUser = { id: string; email: string; fullName: string; platformRole: string; isActive: boolean; lastLoginAt: string | null };
export type TenantAdmin = { id: string; email: string; fullName: string };
export type AuditLog = { id: string; tenantId: string | null; actorUserId: string | null; impersonatedUserId: string | null; action: string; entity: string; entityId: string | null; at: string };
export type AuditLogPage = { items: AuditLog[]; page: number; pageSize: number; totalCount: number };

export type CreatePlatformTenant = {
  tenantName: string;
  slug: string;
  primaryHost: string;
  ownerFullName: string;
  ownerEmail: string;
  ownerPassword: string;
  ownerPhone?: string | null;
  timeZone: string;
  currency: string;
};

export type CreatedPlatformTenant = {
  tenantId: string;
  tenantName: string;
  slug: string;
  primaryHost: string;
  ownerUserId: string;
};

export type UpdatePlatformTenant = Pick<PlatformTenant, "name" | "timeZone" | "currency">;
export type PlatformPlan = { id: string; name: string; description: string | null; maxBranches: number; maxStaffUsers: number; maxProducts: number; featureSetJson: string; status: string };
export type PlatformFeatureFlag = { id: string; code: string; name: string; description: string | null; defaultValue: boolean; isActive: boolean };
export type PlanFeatureFlagValue = { planId: string; featureFlagDefinitionId: string; code: string; isEnabled: boolean };
export type TenantPlan = { tenantId: string; planId: string | null; planName: string | null; status: string | null };
export type TenantFlagOverride = { tenantId: string; featureFlagDefinitionId: string; code: string; isEnabled: boolean; reason: string | null };

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/platform/${path}`, {
    ...init,
    headers: { "content-type": "application/json", ...init?.headers },
    cache: "no-store",
  });
  if (!response.ok) {
    const details = await response.json().catch(() => null) as { message?: string; code?: string } | null;
    throw new Error(details?.message ?? details?.code ?? `Platform request failed (${response.status})`);
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const platformApi = {
  dashboard: () => request<PlatformDashboard>("dashboard"),
  tenants: () => request<PlatformTenant[]>("tenants"),
  createTenant: (body: CreatePlatformTenant) => request<CreatedPlatformTenant>("tenants", { method: "POST", body: JSON.stringify(body) }),
  updateTenant: (id: string, body: UpdatePlatformTenant) => request<PlatformTenant>(`tenants/${encodeURIComponent(id)}`, { method: "PUT", body: JSON.stringify(body) }),
  setSuspended: (id: string, suspended: boolean) => request<void>(`tenants/${encodeURIComponent(id)}/status`, { method: "PATCH", body: JSON.stringify({ suspended }) }),
  domains: () => request<PlatformDomain[]>("domains"),
  attachDomain: (tenantId: string, host: string, isPrimary: boolean) => request<PlatformDomain>(`tenants/${encodeURIComponent(tenantId)}/domains`, { method: "POST", body: JSON.stringify({ host, isPrimary }) }),
  verifyDomain: (id: string, verificationToken: string) => request<PlatformDomain>(`domains/${encodeURIComponent(id)}/verify`, { method: "POST", body: JSON.stringify({ verificationToken }) }),
  users: () => request<PlatformUser[]>("security/users"),
  inviteUser: (body: { email: string; fullName: string; platformRole: "SuperAdmin" | "Support" }) => request<{ user: PlatformUser; inviteToken: string }>("security/users/invite", { method: "POST", body: JSON.stringify(body) }),
  updateUser: (id: string, body: { platformRole: "SuperAdmin" | "Support"; isActive: boolean }) => request<PlatformUser>(`security/users/${encodeURIComponent(id)}`, { method: "PATCH", body: JSON.stringify(body) }),
  tenantAdmins: (tenantId: string) => request<TenantAdmin[]>(`security/tenants/${encodeURIComponent(tenantId)}/admins`),
  startImpersonation: (tenantId: string, targetUserId: string, reason: string, durationMinutes: number) => request<{ accessToken: string; sessionId: string; impersonatedUserName: string; expiresAt: string }>("security/impersonation", { method: "POST", body: JSON.stringify({ tenantId, targetUserId, request: { reason, durationMinutes } }) }),
  endImpersonation: (sessionId: string) => request<void>(`security/impersonation/${encodeURIComponent(sessionId)}/end`, { method: "POST" }),
  auditLogs: (query = "") => request<AuditLogPage>(`security/audit-logs${query ? `?${query}` : ""}`),
  auditExportUrl: () => "/api/platform/security/audit-logs/export",
  plans: () => request<PlatformPlan[]>("plans"),
  savePlan: (body: Omit<PlatformPlan, "id">) => request<PlatformPlan>("plans", { method: "POST", body: JSON.stringify(body) }),
  updatePlan: (id: string, body: Omit<PlatformPlan, "id">) => request<PlatformPlan>(`plans/${encodeURIComponent(id)}`, { method: "PUT", body: JSON.stringify(body) }),
  featureFlags: () => request<PlatformFeatureFlag[]>("plans/flags"),
  saveFeatureFlag: (body: Omit<PlatformFeatureFlag, "id">) => request<PlatformFeatureFlag>("plans/flags", { method: "POST", body: JSON.stringify(body) }),
  setPlanFlag: (planId: string, flagId: string, isEnabled: boolean) => request<PlanFeatureFlagValue>(`plans/${encodeURIComponent(planId)}/flags/${encodeURIComponent(flagId)}`, { method: "PUT", body: JSON.stringify({ isEnabled }) }),
  planFlags: (planId: string) => request<PlanFeatureFlagValue[]>(`plans/${encodeURIComponent(planId)}/flags`),
  tenantPlan: (tenantId: string) => request<TenantPlan>(`plans/tenants/${encodeURIComponent(tenantId)}`),
  assignTenantPlan: (tenantId: string, planId: string) => request<TenantPlan>(`plans/tenants/${encodeURIComponent(tenantId)}`, { method: "PUT", body: JSON.stringify({ planId }) }),
  tenantOverrides: (tenantId: string) => request<TenantFlagOverride[]>(`plans/tenants/${encodeURIComponent(tenantId)}/overrides`),
  setTenantOverride: (tenantId: string, flagId: string, isEnabled: boolean, reason: string) => request<TenantFlagOverride>(`plans/tenants/${encodeURIComponent(tenantId)}/overrides/${encodeURIComponent(flagId)}`, { method: "PUT", body: JSON.stringify({ isEnabled, reason }) }),
};
