import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { RiderDeliveries } from "@/components/admin/rider-deliveries";

export default async function RiderPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("delivery.update-own")) return <AccessDenied />;
  return <RiderDeliveries />;
}
