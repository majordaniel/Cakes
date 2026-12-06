import { CategoryManager } from "@/components/admin/catalog/category-manager";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default function CategoriesPage() { return <Can permission="catalog.manage" fallback={<AccessDenied />}><CategoryManager /></Can>; }
