import { BranchList } from "@/components/admin/branches/branch-list";
import { Can } from "@/components/admin/can";
import { AccessDenied } from "@/components/admin/access-denied";

export default function BranchesPage() { return <Can permission="branches.manage" fallback={<AccessDenied />}><BranchList /></Can>; }
