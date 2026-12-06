"use client";

import { useEffect } from "react";

export function CheckoutSuccessCleanup() {
  useEffect(() => {
    sessionStorage.removeItem("cakeshop-checkout-order");
    sessionStorage.removeItem("cakeshop-checkout-idempotency");
  }, []);
  return null;
}
