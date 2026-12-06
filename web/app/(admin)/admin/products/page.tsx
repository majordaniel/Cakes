import { ProductList } from "@/components/admin/catalog/product-list";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default function ProductsPage() { return <Can permission="catalog.view" fallback={<AccessDenied />}><ProductList /></Can>; }
