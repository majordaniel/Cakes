import { ProductEditor } from "@/components/admin/catalog/product-editor";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default function NewProductPage() { return <Can permission="catalog.manage" fallback={<AccessDenied />}><ProductEditor /></Can>; }
