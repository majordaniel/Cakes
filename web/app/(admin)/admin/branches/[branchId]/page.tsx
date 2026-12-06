import { BranchEditor } from "@/components/admin/branches/branch-editor";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default async function BranchPage({ params }: { params: Promise<{ branchId: string }> }) {
  const { branchId } = await params;
  return <Can permission="branches.manage" fallback={<AccessDenied />}><BranchEditor branchId={branchId} /></Can>;
}
