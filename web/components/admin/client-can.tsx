"use client";

import { useEffect, useState, type ReactNode } from "react";

export function ClientCan({ permission, children }: { permission: string; children: ReactNode }) {
  const [allowed, setAllowed] = useState(false);
  useEffect(() => { let active = true; fetch("/api/auth/admin/session", { cache: "no-store" }).then(r => r.ok ? r.json() as Promise<{ permissions?: string[] }> : null)
    .then(result => { if (active) setAllowed(result?.permissions?.includes(permission) ?? false); }).catch(() => { if (active) setAllowed(false); });
    return () => { active = false; };
  }, [permission]);
  return allowed ? <>{children}</> : null;
}
