import type { paths } from "@/lib/api/generated/schema";

type StaffLogin = paths["/api/v1/auth/staff/login"]["post"]["requestBody"]["content"]["application/json"];
type CustomerLogin = paths["/api/v1/auth/customer/login"]["post"]["requestBody"]["content"]["application/json"];
type CustomerRegister = paths["/api/v1/auth/customer/register"]["post"]["requestBody"]["content"]["application/json"];

function post<T>(path: string, body: T): Promise<Response> {
  return fetch(path, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(body) });
}

export async function postStaffLogin(body: StaffLogin): Promise<Response> {
  return fetch("/api/auth/staff/login", {
    method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(body),
    signal: AbortSignal.timeout(60_000),
  });
}
export async function postCustomerLogin(body: CustomerLogin): Promise<Response> {
  for (let attempt = 0; attempt < 2; attempt++) {
    try {
      const response = await fetch("/api/auth/customer/login", {
        method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(body),
        signal: AbortSignal.timeout(12_000),
      });
      if (response.status < 500 || attempt === 1) return response;
    } catch (error) {
      if (attempt === 1) throw error;
    }
  }
  throw new Error("Customer authentication request failed.");
}
export const postCustomerRegister = (body: CustomerRegister) => post("/api/auth/customer/register", body);
