import { ProductEditor } from "@/components/admin/catalog/product-editor";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default async function ProductPage({ params }: { params: Promise<{ productId: string }> }) {
  const { productId } = await params;
  return <Can permission="catalog.manage" fallback={<AccessDenied />}><ProductEditor initialProductId={productId} /></Can>;
}
