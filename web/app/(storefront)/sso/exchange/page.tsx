import { Suspense } from "react";
import { CustomerSsoExchange } from "@/components/auth/customer-sso-exchange";

export default function SsoExchangePage(){return <Suspense fallback={<main className="mx-auto max-w-lg p-10">Opening your cake shop…</main>}><CustomerSsoExchange/></Suspense>;}
