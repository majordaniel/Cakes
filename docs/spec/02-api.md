# PART C — API DESIGN (`/api/v1`)

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

Conventions: RESTful, plural nouns, `PagedResult<T>` envelope (`items`, `page`, `pageSize`, `total`), RFC 7807 ProblemDetails errors, `Idempotency-Key` header on payment/checkout endpoints, ETag/`RowVersion` for optimistic concurrency on updates, rate limiting on auth and checkout, CORS restricted to tenant domains.

### C1. Public / storefront (tenant from host)
- `GET /store/config` — theme, branches, enabled payment methods, currency, cut-off rules
- `GET /store/categories` (tree) · `GET /store/products?categories=a,b&minPrice=&maxPrice=&sort=&q=&page=&brand=&branchId=` — **filter by multiple categories and price range**, sort (price asc/desc, newest, popularity), search
- `GET /store/products/{slug}` — full detail with option groups, add-ons, images, reviews summary, related products, lead time
- `POST /store/products/{slug}/price-quote` — price for a chosen option combination
- `GET /store/branches/options?fulfilmentType=pickup|delivery&productIds=&zoneId=|lat=&lng=|address=` — branches the customer can choose, already filtered to those that offer the fulfilment type, serve the delivery zone (for delivery), and can make every product; includes address, hours and next available date
- `POST /store/delivery/quote` — resolves delivery zone, fee and eligible branches from an address
- `GET /store/availability?branchId=&productIds=&date=` — available dates/time slots honoring lead time, capacity, holidays
- `GET/POST/PUT/DELETE /store/cart…`
- `POST /store/checkout` · `POST /store/payments/initiate` · `POST /store/payments/webhook/{provider}`
- `GET /store/orders/track?orderNumber=&phoneOrEmail=`
- **Customer auth** (tenant from host): `POST /auth/customer/register|login|otp/request|otp/verify|refresh|logout|forgot-password|reset-password|verify-email|verify-phone|join` (`join` confirms joining this tenant with an existing account) · `POST /auth/customer/sso/exchange` (hub handoff). **Staff auth:** `POST /auth/staff/login|refresh|logout|forgot-password|reset-password|2fa`. Responses never reveal whether an email or phone already has an account (no enumeration), except in the explicit register-versus-sign-in step.
- **Cart persistence:** visitors identify their cart with a cart token (httpOnly cookie via the Next.js BFF, valid 30 days). `POST /store/cart/merge` is called right after sign-in and merges the visitor cart into the customer's cart for this tenant (conflicting branch or fulfilment type returns a choice to keep one). `POST /store/checkout` returns 401 with `code=LOGIN_REQUIRED` for visitors unless `AllowGuestCheckout` is on.
- `POST /store/reviews` (signed-in customers with a completed order)
- `GET /store/pages/{slug}`, `/store/banners`, `/store/faqs`

### C1b. Customer portal (`/store/me/...`: customer JWT plus ownership policy; `TenantId` and `CustomerId` come from the token)
- **Dashboard:** `GET /store/me/dashboard` (active orders, upcoming pickups/deliveries, outstanding balances, wallet balance, recent transactions, upcoming special dates, quick actions)
- **Profile, security, privacy:** `GET/PUT /store/me/profile` · `POST /store/me/change-password` · `POST /store/me/verify-email|verify-phone` · `GET/PUT /store/me/preferences` · `GET/POST/PUT/DELETE /store/me/addresses` · `GET/POST/PUT/DELETE /store/me/special-dates` · `GET /store/me/export` · `POST /store/me/leave` (leave this business)
- **Orders:** `GET /store/me/orders?status=active|completed|cancelled&from=&to=&q=&fulfilmentType=&page=` · `GET /store/me/orders/{id}` (full detail: items with variety/colour/size, add-ons, message on cake, attachments, branch, fulfilment, slot, totals, payments, status history, delivery info, and a server-computed **`availableActions`** list) · `GET /store/me/orders/{id}/timeline` · `GET /store/me/orders/{id}/invoice`
- **Order actions** (all idempotent, state-machine validated, audited):
  - `GET /store/me/orders/{id}/cancellation-quote` · `POST /store/me/orders/{id}/cancel` · `POST /store/me/orders/{id}/cancellation-request`
  - `POST /store/me/orders/{id}/change-request` (before production starts)
  - `POST /store/me/orders/{id}/confirm-receipt` (close the order) · `POST /store/me/orders/{id}/report-issue`
  - `POST /store/me/orders/{id}/reorder` (re-validates price, availability, branch and slots)
- **Payments and transactions:** `POST /store/me/orders/{id}/pay` (balance or retry; returns gateway checkout or bank details) · `POST /store/me/payments/{id}/proof` (upload transfer proof) · `GET /store/me/transactions?type=payment|refund|wallet&status=&from=&to=&orderId=&page=` · `GET /store/me/transactions/{id}` · `GET /store/me/transactions/{id}/receipt` · `GET /store/me/wallet` · `POST /store/me/wallet/top-up` (when enabled)
- **Reviews, support, notifications:** `GET/POST /store/me/reviews` · `GET/POST /store/me/support-tickets` and `POST /store/me/support-tickets/{id}/messages` · `GET /store/me/notifications` and `POST /store/me/notifications/{id}/read`
- **Hub (platform host, account-level):** `GET /hub/me/tenants` (the caller's memberships only) · `POST /hub/me/tenants/{tenantId}/sso-code` (returns the redirect URL carrying a single-use code) · `GET/PUT /hub/me/account` (name, email, phone, password, 2FA) · `DELETE /hub/me/account`

### C2. Admin (tenant staff; permission-protected)
`/admin/branches`, `/admin/delivery-zones`, `/admin/time-slots`, `/admin/capacity`, `/admin/categories`, `/admin/products` (+ images, option-groups, option-values, add-ons, category mapping, branch availability/price override), `/admin/orders` (list, detail, create assisted order, transition, notes, attachments, print slip), `/admin/payments` (record, confirm, reject), `/admin/refunds`, `/admin/production/tickets`, `/admin/production/sheet?branchId=&date=`, `/admin/collection/{orderId}/check`, `/admin/collection/{orderId}/sign-out`, `/admin/deliveries`, `/admin/riders`, `/admin/inventory/*`, `/admin/expenses`, `/admin/cash-ups`, `/admin/ledger`, `/admin/coupons`, `/admin/reviews`, `/admin/customers`, `/admin/cms/*`, `/admin/notifications/templates`, `/admin/users`, `/admin/roles`, `/admin/settings`, `/admin/audit-logs`, `/admin/reports/*`, `/admin/dashboard/*`.

### C3. Platform
`/platform/tenants` (create, suspend, domains, plan, feature flags, impersonate), `/platform/health`, `/platform/audit-logs`.

### C4. Master tenant routing and local development notes
- `/platform/**` endpoints (C3) are served only when the resolved tenant is the master tenant; any other host gets 403 or 404.
- Tenant resolution (A5) normalises the host (lowercase, no port) before looking it up in `TenantDomains`. Development domains: `localhost` (master), `xyz.localhost`, `abc.localhost`.
- Swagger is enabled in Development at `/swagger` on the API host (`http://localhost:5080`). Every API setting, including connection strings, is visible in `appsettings.json` / `appsettings.Development.json` (A10).
- CORS allows `http://localhost:3000` and `http://*.localhost:3000` in Development only.
