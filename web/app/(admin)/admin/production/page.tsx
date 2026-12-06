import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { ProductionBoard } from "@/components/admin/production-board";

export default async function ProductionPage() {
  const permissions = await getStaffPermissions();
  if (!["production.view", "production.manage", "production.update-own"].some(permission => permissions.includes(permission))) return <AccessDenied />;
  return <ProductionBoard canManage={permissions.includes("production.manage")} canSelectBranch={permissions.includes("branches.view")} />;
}
