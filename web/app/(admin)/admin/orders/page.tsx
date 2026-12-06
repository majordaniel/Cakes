import { AccessDenied } from "@/components/admin/access-denied";
import { OrdersWorkspace } from "@/components/admin/orders-workspace";
import { getStaffPermissions } from "@/components/admin/can";

export default async function AdminOrdersPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("orders.view")) return <AccessDenied />;
  return <OrdersWorkspace canCreate={permissions.includes("orders.create")} />;
}
