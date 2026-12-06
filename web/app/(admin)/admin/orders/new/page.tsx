import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { AssistedOrderForm } from "@/components/admin/assisted-order-form";

export default async function AssistedOrderPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("orders.create")) return <AccessDenied />;
  return <AssistedOrderForm canRecordPayment={permissions.includes("payments.manage")} />;
}
