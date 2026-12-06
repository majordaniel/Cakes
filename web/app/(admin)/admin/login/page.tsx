import { Suspense } from "react";
import { StaffLoginForm } from "@/components/auth/staff-login-form";

export default function StaffLoginPage() { return <main className="grid min-h-screen place-items-center bg-background px-5"><section className="app-surface w-full max-w-md space-y-6 p-6 sm:p-8"><div><p className="editorial-eyebrow">CakeShop workspace</p><h1 className="mt-2 font-serif text-3xl font-semibold">Staff sign in</h1><p className="mt-2 text-sm text-muted-foreground">Use your work account to continue.</p></div><Suspense><StaffLoginForm /></Suspense></section></main>; }
