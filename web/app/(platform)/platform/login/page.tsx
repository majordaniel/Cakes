import { Suspense } from "react";
import { StaffLoginForm } from "@/components/auth/staff-login-form";

export default function PlatformLoginPage() { return <section className="app-surface w-full max-w-md space-y-6 p-6 sm:p-8"><div><p className="editorial-eyebrow">Platform administration</p><h1 className="mt-2 font-serif text-3xl font-semibold">Super Admin sign in</h1><p className="mt-2 text-sm text-muted-foreground">Sign in with your platform administrator account.</p></div><Suspense><StaffLoginForm successPath="/platform" /></Suspense></section>; }
