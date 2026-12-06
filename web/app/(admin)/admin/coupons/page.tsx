import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { CouponsWorkspace } from "@/components/admin/promotions/coupons-workspace";

export default async function CouponsPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.includes("promotions.manage")) return <AccessDenied />;
  return <CouponsWorkspace />;
}
