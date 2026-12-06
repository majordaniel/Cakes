import { getStaffPermissions } from "@/components/admin/can";
import { OperationsDashboard } from "@/components/admin/operations-dashboard";
import { RoleDashboard } from "@/components/admin/dashboards/role-dashboard";

export default async function AdminHome() {
  const permissions = await getStaffPermissions();
  if (permissions.includes("reports.view") || permissions.includes("finance.reports") || permissions.includes("reports.view-branch"))
    return <RoleDashboard permissions={permissions} />;
  return <OperationsDashboard permissions={permissions} />;
}
