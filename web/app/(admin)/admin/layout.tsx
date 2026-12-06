import { Suspense, type ReactNode } from "react";
import { headers } from "next/headers";
import { AdminShell } from "@/components/admin/admin-shell";

export default function AdminLayout({ children }: { children: ReactNode }) {
  return <Suspense fallback={<div className="p-6 text-sm text-muted-foreground" role="status">Loading workspace…</div>}><AdminLayoutContent>{children}</AdminLayoutContent></Suspense>;
}

async function AdminLayoutContent({ children }: { children: ReactNode }) {
  if ((await headers()).get("x-pathname") === "/admin/login") return children;
  return <AdminShell>{children}</AdminShell>;
}
