import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { OrderDetailWorkspace } from "@/components/admin/order-detail-workspace";

export default async function AdminOrderDetailPage({ params }: { params: Promise<{ orderId: string }> }) {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("orders.view")) return <AccessDenied />;
  const { orderId } = await params;
  const canTransition = ["orders.create", "orders.manage", "payments.confirm", "production.manage", "collection.manage", "collection.sign-out", "delivery.manage", "delivery.update-own", "refunds.approve"].some(permission => permissions.includes(permission));
  return <OrderDetailWorkspace orderId={orderId} canManage={permissions.includes("orders.manage")} canReassign={permissions.includes("orders.reassign-branch")} canTransition={canTransition} permissions={permissions} />;
}
