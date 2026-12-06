import Link from "next/link";
import { Suspense } from "react";
import { CustomerAuthForm } from "@/components/auth/customer-auth-form";

export default function CustomerRegisterPage() { return <main className="mx-auto grid min-h-[calc(100vh-4rem)] max-w-7xl place-items-center px-5 py-12"><section className="w-full max-w-md space-y-6 rounded-xl border bg-card p-8 shadow-sm"><div><p className="text-sm font-semibold text-primary">Join us</p><h1 className="mt-2 text-2xl font-semibold">Create your account</h1><p className="mt-1 text-sm text-muted-foreground">One account for your cake shop favourites.</p></div><Suspense><CustomerAuthForm mode="register" /></Suspense><p className="text-center text-sm text-muted-foreground">Already have an account? <Link className="font-medium text-primary underline-offset-4 hover:underline" href="/login">Sign in</Link></p></section></main>; }
