import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { PaymentsInbox } from "@/components/admin/payments-inbox";

export default async function AdminPaymentsPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("payments.view")) return <AccessDenied />;
  return <PaymentsInbox canConfirm={permissions.includes("payments.confirm")} />;
}
