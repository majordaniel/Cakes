import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { InventoryWorkspace } from "@/components/admin/inventory/inventory-workspace";

const sections = ["ingredients", "stock", "suppliers", "purchase-orders", "transfers", "wastage", "counts", "recipes", "alerts", "reports"] as const;
type Section = typeof sections[number];

export default async function InventorySectionPage({ params }: { params: Promise<{ section: string }> }) {
  const [{ section: raw }, permissions] = await Promise.all([params, getStaffPermissions()]);
  if (!sections.includes(raw as Section)) return <AccessDenied />;
  const section = raw as Section;
  const required = section === "reports" ? "reports.view-stock" : null;
  if (required ? !permissions.includes(required) : !permissions.some(x => ["inventory.view", "inventory.manage"].includes(x))) return <AccessDenied />;
  return <InventoryWorkspace section={section} permissions={permissions} />;
}
