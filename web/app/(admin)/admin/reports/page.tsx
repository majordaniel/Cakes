import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { ReportsWorkspace } from "@/components/admin/reports/reports-workspace";

const allowed = ["reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production", "reports.view-delivery", "reports.view-stock", "reports.view-marketing", "finance.reports"];

export default async function ReportsPage() {
  const permissions = await getStaffPermissions();
  if (!allowed.some(permission => permissions.includes(permission))) return <AccessDenied />;
  return <ReportsWorkspace permissions={permissions} />;
}
