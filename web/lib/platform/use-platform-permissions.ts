"use client";

import { useEffect, useState } from "react";

export function usePlatformPermissions() {
  const [permissions, setPermissions] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  useEffect(() => {
    fetch("/api/auth/admin/session", { cache: "no-store" })
      .then(async response => response.ok ? response.json() as Promise<{ permissions?: string[] }> : { permissions: [] })
      .then(session => setPermissions(session.permissions ?? []))
      .catch(() => setPermissions([]))
      .finally(() => setLoading(false));
  }, []);
  return { permissions, loading, can: (permission: string) => permissions.includes(permission) };
}
