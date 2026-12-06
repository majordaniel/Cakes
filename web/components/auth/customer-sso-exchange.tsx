"use client";
/* eslint-disable react-hooks/set-state-in-effect */

import { useEffect, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";

export function CustomerSsoExchange(){const params=useSearchParams();const router=useRouter();const [error,setError]=useState("");useEffect(()=>{const code=params.get("code");if(!code){setError("This shop link is missing its sign-in code.");return;}fetch("/api/auth/customer/sso/exchange",{method:"POST",headers:{"content-type":"application/json"},body:JSON.stringify({code})}).then(async r=>{if(!r.ok)throw new Error("This sign-in link has expired or was already used. Return to My Cake Shops and try again.");router.replace("/account");router.refresh();}).catch(e=>setError(e instanceof Error?e.message:"Could not sign in to this cake shop."));},[params,router]);return <main className="mx-auto max-w-lg space-y-4 px-5 py-16 text-center"><h1 className="text-2xl font-semibold">Opening your cake shop</h1>{error?<p role="alert" className="text-sm text-destructive">{error}</p>:<p className="text-sm text-muted-foreground">Securely signing you in…</p>}</main>;}
