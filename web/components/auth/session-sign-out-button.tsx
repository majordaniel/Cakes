"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";

type SessionSignOutButtonProps = {
  sessionPath: string;
  logoutPath: string;
  redirectPath: string;
  className?: string;
};

export function SessionSignOutButton({ sessionPath, logoutPath, redirectPath, className }: SessionSignOutButtonProps) {
  const router = useRouter();
  const [authenticated, setAuthenticated] = useState(false);

  useEffect(() => {
    let active = true;
    fetch(sessionPath, { cache: "no-store" })
      .then(response => response.ok ? response.json() as Promise<{ authenticated?: boolean }> : { authenticated: false })
      .then(session => { if (active) setAuthenticated(Boolean(session.authenticated)); })
      .catch(() => { if (active) setAuthenticated(false); });
    return () => { active = false; };
  }, [sessionPath]);

  if (!authenticated) return null;

  async function signOut() {
    await fetch(logoutPath, { method: "POST" });
    setAuthenticated(false);
    router.replace(redirectPath);
    router.refresh();
  }

  return <button type="button" onClick={() => void signOut()} className={className}>Sign out</button>;
}
