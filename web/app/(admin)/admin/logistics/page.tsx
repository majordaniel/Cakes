import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { LogisticsBoard } from "@/components/admin/logistics-board";

export default async function LogisticsPage() {
  const permissions = await getStaffPermissions();
  if (!["delivery.view", "delivery.manage"].some(permission => permissions.includes(permission))) return <AccessDenied />;
  return <LogisticsBoard />;
}
