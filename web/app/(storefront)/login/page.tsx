import Link from "next/link";
import { Suspense } from "react";
import { CustomerAuthForm } from "@/components/auth/customer-auth-form";

export default function CustomerLoginPage() { return <main className="mx-auto grid min-h-[calc(100vh-4rem)] max-w-7xl place-items-center px-5 py-12"><section className="app-surface w-full max-w-md space-y-6 p-6 sm:p-8"><div><p className="editorial-eyebrow">Welcome back</p><h1 className="mt-2 font-serif text-3xl font-semibold">Sign in to your account</h1><p className="mt-2 text-sm text-muted-foreground">Your cake orders and favourites are waiting.</p></div><Suspense><CustomerAuthForm mode="login" /></Suspense><p className="text-center text-sm text-muted-foreground">New here? <Link className="font-semibold text-primary underline-offset-4 hover:underline" href="/register">Create an account</Link></p></section></main>; }
