import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { CollectionScreen } from "@/components/admin/collection-screen";

export default async function CollectionPage() {
  const permissions = await getStaffPermissions();
  if (!["collection.view", "collection.manage", "collection.sign-out"].some(permission => permissions.includes(permission))) return <AccessDenied />;
  return <CollectionScreen canCheck={permissions.includes("collection.manage")} canSignOut={permissions.includes("collection.sign-out")} />;
}
