import type { ReactNode } from "react";
import { Suspense } from "react";
import { headers } from "next/headers";
import { PlatformShell } from "@/components/platform/platform-shell";

export default function PlatformLayout({ children }: { children: ReactNode }) {
  return <Suspense fallback={<div className="p-6 text-sm text-muted-foreground" role="status">Loading platform…</div>}><PlatformLayoutContent>{children}</PlatformLayoutContent></Suspense>;
}

async function PlatformLayoutContent({ children }: { children: ReactNode }) {
  const originalPath = (await headers()).get("x-pathname");
  const isLogin = originalPath === "/" || originalPath === "/platform/login";
  return <PlatformShell isLogin={isLogin}>{children}</PlatformShell>;
}
