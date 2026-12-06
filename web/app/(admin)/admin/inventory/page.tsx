import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { InventoryWorkspace } from "@/components/admin/inventory/inventory-workspace";

export default async function InventoryPage() {
  const permissions = await getStaffPermissions();
  if (!permissions.some(x => ["inventory.view", "inventory.manage"].includes(x))) return <AccessDenied />;
  return <InventoryWorkspace section="ingredients" permissions={permissions} />;
}
