"use client";

import { useEffect, useState } from "react";
import { platformApi, type PlatformUser } from "@/lib/api/platform";

export default function PlatformUsersPage() {
  const [users, setUsers] = useState<PlatformUser[]>([]); const [message, setMessage] = useState("");
  const load = () => platformApi.users().then(setUsers).catch(error => setMessage(error instanceof Error ? error.message : "Could not load users."));
  useEffect(() => { void load(); }, []);
  async function invite() { const email = window.prompt("Email"); const fullName = window.prompt("Full name"); if (!email || !fullName) return; const result = await platformApi.inviteUser({ email, fullName, platformRole: "Support" }); setMessage(`Invite token: ${result.inviteToken}`); load(); }
  async function toggle(user: PlatformUser) { await platformApi.updateUser(user.id, { platformRole: user.platformRole as "SuperAdmin" | "Support", isActive: !user.isActive }); load(); }
  return <section className="space-y-6"><div className="flex items-start justify-between gap-4"><div><p className="text-sm font-medium text-primary">Access control</p><h1 className="mt-1 text-3xl font-semibold">Platform users</h1><p className="mt-2 text-sm text-muted-foreground">Super Admin manages platform access; Support is read-mostly and may impersonate for investigation.</p></div><button onClick={invite} className="rounded-lg bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground">Invite user</button></div>{message && <p role="status" className="rounded-lg border bg-card p-3 text-sm">{message}</p>}<div className="overflow-x-auto rounded-xl border bg-card"><table className="w-full text-left text-sm"><thead><tr className="border-b"><th className="p-4">Name</th><th className="p-4">Email</th><th className="p-4">Role</th><th className="p-4">Status</th><th className="p-4" /></tr></thead><tbody>{users.map(user => <tr key={user.id} className="border-b last:border-0"><td className="p-4">{user.fullName}</td><td className="p-4">{user.email}</td><td className="p-4">{user.platformRole}</td><td className="p-4">{user.isActive ? "Active" : "Suspended"}</td><td className="p-4 text-right"><button onClick={() => toggle(user)} className="underline">{user.isActive ? "Suspend" : "Activate"}</button></td></tr>)}</tbody></table></div></section>;
}
