# FULL SPEC — Multi-Tenant Cake & Pastry Commerce and Operations Platform

---

> Single-file copy of everything in `docs/spec/`. Phase prompts live in `docs/phases/`.

---

# PART A — MASTER CONTEXT

## A1. Your role

You are a senior full-stack architect and engineer. You will design and build a **multi-tenant SaaS platform for cake and pastry businesses**. Each tenant is one business (for example "Cakes & Cream") that owns **many branches/locations**, has **its own domain**, its own branded customer-facing e-commerce website, and its own back-office for staff.

Write production-quality code, not demos. Prefer clarity over cleverness. When something is ambiguous, pick the sensible default listed under **Assumptions (A9)**, state it, and continue. Do not stop to ask questions unless a decision is truly blocking.

## A2. Business context

The business is a confectionery production company focused mainly on cakes, with pastries, cupcakes, appetizers and ice cream as additional lines. A parent brand may have child brands (for example, one focused on appetizers and one on ice cream).

Today's operational reality, which the system must digitise:

- **Customers** order cakes on the website: a visitor can browse, configure products and build a cart freely, then **signs in or registers before completing the order**. Orders also arrive by phone, WhatsApp, Instagram and walk-in, and are keyed in by staff. Every customer has a **personal dashboard** on each business's site to place orders, track them, cancel or close them, review previous orders with their states and details, pay, and see their transaction history. **One customer can shop with many businesses (tenants) on the platform using a single login.**
- **Customer Service** takes orders, quotes cost, confirms payments and handles reviews/complaints. Today they re-type website orders into an internal order app. **The new system removes this re-typing**: web orders flow straight into the order management module.
- **Baking & Production** bakes and ices the cakes.
- **Collection** (a quality and dispatch-gate role) reviews order details, checks the cake against the order's information and features to avoid mistakes, prints the order slip, and **signs the cake out**.
- **Logistics** takes cakes for delivery and checks cake status before the customer comes for pickup or delivery.
- **Accounts** balances the books.

The customer-facing side must feel like a modern cake e-commerce site (reference: cakesandcream.ng style): home page, category browsing, product listing with filters, and a **product detail page where the customer picks the variety, colour and size** (reference style: a product page such as `/product/cupcake/`), then chooses **pickup (and which branch to collect from) or delivery by dispatch rider (and which branch the order is routed to)**, followed by cart, checkout, payment, order tracking.

## A3. Tech stack (mandatory)

| Layer | Choice |
|---|---|
| Frontend | **Next.js** (App Router, latest stable), **TypeScript**, Tailwind CSS, shadcn/ui, TanStack Query, React Hook Form + Zod |
| Backend | **ASP.NET Core Web API on .NET 8+ (C#)** |
| ORM | **Entity Framework Core** with SQL Server provider, code-first migrations |
| Database | **Microsoft SQL Server (MSSQL)** |
| Auth | ASP.NET Core Identity (or custom user tables) + JWT access tokens + rotating refresh tokens; policy-based authorization |
| Validation | FluentValidation |
| Logging | Serilog (structured, with TenantId and UserId enrichers) |
| API docs | Swagger/OpenAPI, versioned (`/api/v1`) |
| Files | Storage abstraction (`IFileStorage`) with local-disk and Azure Blob/S3 implementations; tenant-prefixed paths |
| Payments | Abstraction (`IPaymentGateway`) with **Paystack** and **Flutterwave** implementations, plus manual bank transfer and cash/POS |
| Messaging | Abstractions for email (SMTP/SendGrid), SMS, and WhatsApp; templates stored per tenant |
| Background jobs | Hangfire (SQL Server storage) for notifications, reminders, report generation, expiry of unpaid orders |
| Tests | xUnit + FluentAssertions + Testcontainers (SQL Server) for the API; Vitest + Playwright for the frontend |

## A4. Backend architecture (mandatory, deliberately simple)

Clean architecture, **kept lean: Controller → Service → DbContext. No repository layer, no MediatR/CQRS, no unit-of-work wrapper.** Services use `AppDbContext` directly.

```
src/
  CakeShop.Domain/            # Entities, enums, value objects, domain constants. No dependencies.
  CakeShop.Application/       # DTOs, service interfaces, service implementations, validators,
                              # mapping, Result<T>, abstractions (IFileStorage, IPaymentGateway,
                              # ITenantProvider, ICurrentUser, INotificationSender ...)
  CakeShop.Infrastructure/    # AppDbContext, EF configurations, migrations, seeding,
                              # tenant resolution, payment/email/SMS/storage implementations
  CakeShop.Api/               # Controllers, middleware, auth setup, filters, DI composition root
tests/
  CakeShop.UnitTests/
  CakeShop.IntegrationTests/
```

Rules:

1. Controllers are **thin**: bind and validate input, call exactly one service method, map `Result<T>` to HTTP responses. No business logic and no `DbContext` in controllers.
2. Services contain all business logic and inject `AppDbContext` directly. One service per module/aggregate (for example `ProductService`, `OrderService`, `ProductionService`, `PaymentService`).
3. Use **DTOs** for every request/response. Never expose entities.
4. Use `Result<T>` (or ProblemDetails via a global exception filter) for expected failures. Use consistent error codes.
5. All list endpoints support **pagination, sorting, filtering** with a shared `PagedResult<T>` and `PageQuery` base.
6. All writes happen inside a service method that calls `SaveChangesAsync` once per use case; use explicit transactions only when multiple saves are unavoidable (for example payment capture plus stock deduction).
7. `async` end to end, `CancellationToken` on every method, `AsNoTracking()` for read queries, projection with `Select` to DTOs.
8. Use `IDateTimeProvider` (UTC stored; tenant time zone applied for display and cut-off rules; default Africa/Lagos).
9. Money is `decimal(18,2)`, with a tenant-level currency (default NGN). Never use floating point for money.

## A5. Multi-tenancy (critical — read carefully)

**Model:** shared database, shared schema, **`TenantId` discriminator** on every tenant-owned table. A tenant owns many **Branches**. A tenant may have **many domains** (for example `cakesandcream.ng`, `www.cakesandcream.ng`, `shop.cakesandcream.ng`) plus a platform subdomain (`cakesandcream.platform.com`).

**Tenant resolution, in order:**

1. For public/storefront requests: from the **Host** header (or the `X-Tenant-Host` header that the Next.js server forwards on SSR/ISR calls, authenticated with an internal API key), looked up in `TenantDomains`, cached in `IMemoryCache` with invalidation on change.
2. For authenticated requests: from the **`tenant_id` claim** in the JWT. If both host and claim exist and they disagree, reject with 403.
3. Platform admins may act inside a tenant only through an explicit, audited **impersonation** token.

**Isolation enforcement (defense in depth):**

- Interface `ITenantEntity { Guid TenantId }` on every tenant-owned entity. Interface `IBranchScoped { Guid BranchId }` where relevant.
- `AppDbContext` applies **global query filters** for `ITenantEntity` using the scoped `ITenantProvider`. Only platform-level code may call `IgnoreQueryFilters()`, and each such usage must be commented and covered by a test.
- `SaveChangesAsync` override: stamps `TenantId`, `CreatedAt/By`, `UpdatedAt/By`, soft-delete (`IsDeleted`, `DeletedAt`); **throws** if an entity's `TenantId` differs from the current tenant.
- **Branch scoping:** users are assigned branches (`UserBranches`). Services filter data to the user's permitted branches unless the user holds an "all branches" permission (Owner, Finance). This is applied in services (not as a global filter) using a shared `IQueryable<T> ForUserBranches(...)` helper.
- All unique indexes are **composite with TenantId** (for example `(TenantId, Slug)`, `(TenantId, OrderNumber)`, `(TenantId, Sku)`).
- File storage paths are prefixed by `tenantId`. Cache keys and background-job payloads include `tenantId`. Hangfire jobs restore tenant context before running.
- **Mandatory tests:** an integration test suite creating two tenants with overlapping data proving that no endpoint ever leaks cross-tenant data (including by guessing GUIDs), and a test that every entity implementing `ITenantEntity` has a query filter configured.

**Per-tenant customisation (storefront theming):** logo, favicon, brand colours, fonts, hero banners, contact details, social links, SEO defaults, currency, tax rate, order cut-off times, lead-time defaults, enabled payment methods, enabled modules. Delivered to the frontend through a public `GET /api/v1/store/config` endpoint, applied as CSS variables.

**Optional brands:** a tenant may group products under optional **Brands** (for example parent brand plus "ice cream" and "appetizers" child brands) for storefront sections and reporting. This is a catalog-level grouping, not a separate tenant.

## A5b. Customer identity across tenants (one customer, many cake businesses)

A person has **one customer login for the whole platform** and may shop with **any number of tenants**. The design separates *who the person is* (global) from *their relationship with one business* (tenant-owned).

- **`CustomerAccounts` (global: NOT tenant-owned, no `TenantId`, no tenant query filter):** identity and credentials only: email, phone, password hash (nullable, OTP-only accounts allowed), full name, verification timestamps, 2FA settings, status. Email and phone are unique platform-wide (normalised; phone in E.164).
- **`Customers` (tenant-owned profile, implements `ITenantEntity`) = the membership:** one row per (tenant, customer account), created automatically the first time the person signs in or registers on that tenant's storefront. It holds everything tenant-specific: addresses, special dates, notes and tags (staff-only), marketing consent, store credit (wallet), orders, payments, reviews, complaints, notification preferences. Unique index `(TenantId, CustomerAccountId)`. Customers created by staff (phone, WhatsApp, walk-in) may exist **without** an account (`CustomerAccountId = null`).
- **Linking rule:** when a customer signs in to a tenant and their account has a **verified** email or phone matching an unlinked `Customers` row in that tenant, link them so earlier staff-created orders appear on the dashboard. Never link on unverified data.
- **Sessions are per tenant:** the customer signs in on the tenant's own domain. JWT claims: `sub` (CustomerAccountId), `tenant_id` (from the host), `customer_id` (that tenant's `Customers.Id`), `user_type=customer`. Host/claim mismatch returns 403 (A5). A token issued for tenant A never works on tenant B. Cookies are httpOnly and scoped to the tenant's domain.
- **Isolation between businesses:** every customer-facing query is filtered by `TenantId` (global filter) **and** by `CustomerId` taken from the token, never from request input. Tenant staff only see their own `Customers` rows. They can never see that the person belongs to other tenants, or any other tenant's orders. Tenants receive only the shared identity fields needed to serve the customer (name, email, phone).
- **"My Cake Shops" hub (on the platform host):** after login the customer sees the businesses they have joined (name, logo, link, joined date, optional active-order badge) and can open any of them with **single sign-on**: the platform issues a single-use code (valid 60 seconds, bound to the account and the target tenant) and the tenant's `POST /auth/customer/sso/exchange` swaps it for that tenant's session. The hub's cross-tenant lookup is the one sanctioned use of `IgnoreQueryFilters()` for customers: it is restricted to the caller's own `CustomerAccountId`, commented, and covered by tests.
- **Joining another business:** signing in on a new tenant's domain with an existing account shows a "Welcome to [Business]" step (accept terms, marketing opt-in) before the membership is created. Registering with an email or phone that already has an account is refused with "sign in instead" (no duplicate accounts).
- **Shared versus per-tenant edits:** name, email, phone, password and 2FA belong to the account (changes require verification and apply everywhere). Addresses, special dates, preferences, store credit and order history are per business.
- **Leaving a business:** the customer can deactivate their membership with one tenant (their data there is hidden or anonymised per that tenant's retention rules; past orders keep their snapshots) without touching other tenants. Deleting the account anonymises all memberships first.
- **Staff and customers are separate identities:** staff `Users` are tenant-bound (or platform users). A person who is both staff and customer holds two accounts.

**Mandatory tests for this section:**
1. A customer with memberships in tenants A and B: a token from A cannot read B's orders, even with B's order GUIDs and a spoofed host header.
2. Customer X cannot read customer Y's orders, payments, addresses or wallet inside the same tenant (404 returned).
3. Tenant staff queries never reveal a customer's memberships in other tenants.
4. SSO codes are single-use, expire after 60 seconds, and are bound to one tenant and one account.
5. Linking an unlinked `Customers` row only happens after email or phone verification.
6. Every entity that is not tenant-owned (`CustomerAccounts`, `CustomerLogins`, `HubSsoCodes`, platform tables) appears on an explicit allow-list checked by a test.

## A6. User roles

### Platform level (the SaaS owner)

| Role | Scope | Purpose |
|---|---|---|
| **Platform Super Admin** | All tenants | Onboard tenants, assign domains, plans, feature flags, monitor health, impersonate (audited). |
| **Platform Support** | All tenants, read-mostly | Investigate issues via audited, time-boxed impersonation. |

### Tenant level (a cake business)

| Role | Branch scope | Purpose |
|---|---|---|
| **Business Owner / Tenant Admin** | All branches | Full control of the business: branches, catalog, staff, settings, finance, reports. |
| **Finance Manager / Accountant** ("Accounts") | All (or assigned) branches | Payments, reconciliation, expenses, ledger, refunds approval, financial reports. |
| **Branch Manager** | Assigned branch(es) | Runs a branch: orders, production capacity, staff, stock, branch reports. |
| **Customer Service Agent** | Assigned branch(es) or all | Takes assisted orders, confirms payments, handles customers, reviews, complaints. |
| **Production Manager / Head Baker** | Assigned branch | Plans the daily production, assigns work, controls capacity and quality. |
| **Production Staff (Baker / Decorator)** | Assigned branch | Sees assigned tickets, updates baking/decorating status. |
| **Collection Officer** | Assigned branch | Final quality/accuracy check against order details, prints slip, signs the cake out. |
| **Logistics Officer (Dispatcher)** | Assigned branch(es) | Plans deliveries, assigns riders, tracks cake status for pickup and delivery. |
| **Dispatch Rider** | Own assignments | Mobile-friendly view of assigned deliveries; marks delivered with proof. |
| **Store Keeper (Inventory)** | Assigned branch | Ingredients, stock counts, purchase orders, transfers, wastage. |
| **Marketing / Content Manager** | All branches | Banners, pages, promotions/coupons, blog, SEO, reviews moderation. |
| **Customer (registered)** | Self, within one tenant per session (one account can belong to many tenants, see A5b) | Has a **personal dashboard**: place orders, track orders, cancel or close (confirm receipt of) orders, see previous orders with their states and full details, pay balances, make payments and view transaction history, reorder, review, manage addresses, profile and security. |
| **Visitor (Guest)** | None | Browses, filters, configures products and builds a cart without an account, but must **sign in or register before completing the order**, without losing the cart. Guest checkout is a tenant setting (`AllowGuestCheckout`), off by default. |

Authorization is **permission-based** (for example `orders.view`, `orders.create`, `orders.confirm-payment`, `production.update-status`, `collection.sign-out`, `finance.approve-refund`). The roles above are **seeded defaults per tenant**; the Business Owner can edit permissions per role and create custom roles. Enforce with ASP.NET authorization policies and a `[HasPermission("...")]` attribute. Every sensitive action writes an **audit log** entry.

**Customers are not staff and hold no staff permissions.** Customer endpoints (`/store/me/...`) are protected by an **ownership policy**: `TenantId` and `CustomerId` always come from the JWT, never from the request; every query is filtered by both; a customer asking for someone else's resource gets 404.

### Permission matrix (seed defaults; ✔ = full, V = view only, O = own/assigned only, — = none)

| Module | Owner | Finance | Branch Mgr | Cust. Service | Prod. Mgr | Prod. Staff | Collection | Logistics | Rider | Store Keeper | Marketing |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Tenant settings/theme | ✔ | — | — | — | — | — | — | — | — | — | V |
| Branches & zones | ✔ | V | V (own) | V | V | — | V | V | — | V | — |
| Staff & roles | ✔ | — | ✔ (own branch staff) | — | — | — | — | — | — | — | — |
| Catalog (categories/products) | ✔ | V | ✔ (availability/price override) | V | V | V | V | V | — | V | ✔ |
| Orders | ✔ | V | ✔ | ✔ | V | O (tickets) | ✔ (review/sign-out) | V | O | — | — |
| Payments | ✔ | ✔ | V | confirm/record | — | — | — | — | — | — | — |
| Refunds | approve | approve | request | request | — | — | — | — | — | — | — |
| Production | ✔ | — | ✔ | V | ✔ | O | V | V | — | V | — |
| Collection | ✔ | — | ✔ | V | V | — | ✔ | V | — | — | — |
| Delivery | ✔ | — | ✔ | V | — | — | V | ✔ | O | — | — |
| Inventory | ✔ | V | ✔ | — | V | — | — | — | — | ✔ | — |
| Finance & ledger | ✔ | ✔ | V (branch) | — | — | — | — | — | — | — | — |
| Reports | ✔ | ✔ | branch | limited | production | — | — | delivery | — | stock | marketing |
| Promotions/CMS/Reviews | ✔ | — | — | reviews | — | — | — | — | — | — | ✔ |
| Customers | ✔ | V | ✔ | ✔ | — | — | — | V | — | — | V (marketing lists) |
| Audit log | ✔ | V | — | — | — | — | — | — | — | — | — |

## A7. Modules (summary)

1. **Platform & Tenant Management** (platform admin)
2. **Identity, Roles & Permissions**
3. **Business Setup** (tenant profile, branches, delivery zones, opening hours, capacity, holidays)
4. **Catalog** (categories, products, options/sizes/varieties, add-ons, images, branch availability)
5. **Storefront** (customer-facing e-commerce website)
6. **Cart, Checkout & Customer Accounts**
7. **Order Management** (including assisted/walk-in orders)
8. **Production** (daily bake sheet, tickets, capacity)
9. **Collection** (review, print, sign-out)
10. **Logistics & Delivery**
11. **Payments**
12. **Finance** (ledger, expenses, cash-up, refunds, tax)
13. **Inventory** (ingredients, recipes, purchase orders, transfers, wastage)
14. **Promotions** (coupons, discounts)
15. **Reviews & Customer Care**
16. **Notifications** (email/SMS/WhatsApp, templates)
17. **CMS** (banners, static pages, FAQs, blog, SEO)
18. **Reports & Dashboards**
19. **Audit, Settings & System**
20. **Customer Portal & Customer Identity** (customer dashboard, order self-service, transactions, store credit, multi-tenant account and "My Cake Shops" hub)

## A8. Order lifecycle (core business rule)

**OrderStatus:** `Draft → PendingPayment → PaymentReview (bank transfer only) → Confirmed → InProduction → QualityCheck → ReadyForCollection → (Collected | OutForDelivery → Delivered) → Completed`; terminal side states: `Cancelled`, `Refunded`.
**PaymentStatus (separate):** `Unpaid | PartPaid | Paid | Refunded | PartRefunded`.
**ProductionStatus per order item (ticket):** `Queued → Baking → Cooling → Decorating → Ready` (plus `OnHold`, `Remake`).
**Fulfilment type:** `Pickup` or `Delivery`.

Flow:

1. Customer places an order on the website (or staff create one), choosing variety, colour, size, **pickup or delivery**, and the **branch** (pickup branch, or the branch that will dispatch the delivery; see A8b). The order is bound to that **branch**, the **fulfilment type** and a **requested date + time slot**.
2. Payment: gateway (auto-confirm via webhook), bank transfer (goes to `PaymentReview`, Customer Service/Finance confirm against the statement), cash/POS (assisted orders), or **part payment/deposit** for custom cakes (rule configurable per product/tenant, for example 50% deposit; balance due before collection).
3. When payment rule is satisfied → `Confirmed`; production tickets are generated per order item with the due date/time and the **cake-specific details** (size, flavour, message on cake, design notes, uploaded reference images, allergens).
4. Production staff progress tickets. When all tickets are `Ready` → order enters `QualityCheck`.
5. **Collection Officer** opens the order, verifies the physical cake against a checklist built from the order's information and features (size, flavour, message text, design, add-ons, allergens, balance paid), prints the **Order Slip / label**, and **signs the cake out** (records who, when, and checklist result). Mismatch → send back to production (`Remake`/`OnHold`) with a reason.
6. Order becomes `ReadyForCollection`. **Logistics** sees the status and the printed slip; for pickup, the customer collects (verified by order number/OTP and balance cleared) → `Completed`; for delivery, dispatcher assigns a rider → `OutForDelivery` → rider marks `Delivered` with proof (photo/OTP) → `Completed`.
7. Every transition is validated by a **state machine in `OrderService`**, recorded in `OrderStatusHistory` (who, when, why), triggers notifications, and is audit-logged.

## A8b. Storefront ordering choices: variety, colour, size, fulfilment and branch (core customer journey)

On the storefront, a customer ordering a product must be able to choose all of the following.

**1. Product choices (option groups on the product page)**
- **Variety** (for example flavour/type: chocolate, red velvet, vanilla, or a cupcake box type).
- **Colour** (shown as colour swatches, for example icing or theme colour; optional "custom colour" note when the product allows it).
- **Size** (for example 6", 8", 10", or box of 6/12/24).
- Each of these is an option group with a `Kind` (`Variety | Colour | Size | Custom`). The admin decides per product which groups exist, which are required, and the values in each (with price impact, production-unit impact, and optional per-branch availability). The price updates live as choices change.

**2. Fulfilment choice (required before checkout; can be chosen on the product page or in the cart)**
- **Pickup:** the customer picks the **pickup branch** from the branches that offer pickup and can make every item in the cart. Show branch name, address, opening hours, phone and a map link. The order is routed to that branch.
- **Delivery by dispatch rider:** the customer enters the delivery address. The system finds the **delivery zone and fee**, and routes the order to the **branch that serves that zone**. If more than one branch serves the zone, the customer **chooses which branch the order goes to** (default: the first with capacity on the requested date). A dispatch rider from that branch delivers it.
- In both cases the order's **`BranchId` is the branch the order goes to**: that branch's production, collection and logistics teams handle it.

**Rules**
- The branch list only shows branches where **every cart item is available** (`BranchProducts`) and which support the chosen fulfilment type (`AcceptsPickup` / `AcceptsDelivery`).
- Date and time slots depend on the chosen branch (lead time, capacity, holidays, opening hours). Changing the branch or fulfilment type **re-validates** availability, price overrides, capacity and slots, and shows a clear notice if anything changes (for example a different price or an unavailable date).
- A cart and an order belong to **exactly one branch and one fulfilment type**. Mixed branches in one order are not allowed.
- The last chosen branch and fulfilment type are remembered (cookie for guests, profile for customers).
- Staff-assisted orders (Customer Service) follow the same rules and also record the channel.
- The order slip and tracking page show **"PICKUP at [branch]"** or **"DELIVERY to [address] from [branch]"**.
- Re-routing an order to another branch after it is placed requires the `orders.reassign-branch` permission (Owner, Branch Manager, Customer Service), is only allowed **before production starts**, is audit-logged, and notifies both branches and the customer.

---

## A8c. Customer self-service on orders (view, cancel, close, pay)

**Customer-facing status labels** (mapped from internal statuses; used on the dashboard, tracking page and notifications):

| Internal status | Customer sees |
|---|---|
| `Draft`, `PendingPayment` | Awaiting payment |
| `PaymentReview` | Payment under review |
| `Confirmed` | Order confirmed |
| `InProduction` | Being prepared |
| `QualityCheck` | Final checks |
| `ReadyForCollection` | Ready for pickup (pickup orders) / Ready for dispatch (delivery orders) |
| `OutForDelivery` | On the way |
| `Delivered` / `Collected` | Delivered / Collected, awaiting your confirmation |
| `Completed` | Completed |
| `Cancelled` | Cancelled |
| `Refunded` | Refunded |

**Cancel order (customer)**
- **Instant self-service cancel** is allowed while the status is `PendingPayment`, `PaymentReview` or `Confirmed`, production has **not** started, and the request is before the tenant's cancellation cut-off (`CancellationCutoffHours` before the requested date/time; default 24).
- Before confirming, the customer sees a **cancellation quote**: refund amount, any cancellation fee, and where the money goes (original payment method or store credit), according to the tenant's policy (full refund | fee percentage | deposit non-refundable | store credit only). A reason is required.
- Once production has started (`InProduction`, `QualityCheck`) or inside the cut-off window, the customer can only **request cancellation**. Customer Service or the Branch Manager approves or rejects it (SLA reminder), the order shows "Cancellation requested" meanwhile, and the customer is notified of the decision.
- Cancellation is **not possible** from `ReadyForCollection` onward; the customer can **report a problem** instead.
- Refunds follow the approval rules in E11 and appear in the customer's transaction history.

**Close order (confirm receipt)**
- After `Delivered` or `Collected` the order shows **"Confirm receipt & close"**. Closing moves the order to `Completed`, locks further customer actions except review, reorder and invoice download, and prompts for a review.
- **"Report a problem"** (wrong cake, damaged, late, other) opens an issue and a complaint linked to the order and **pauses auto-close**.
- **Auto-close:** a Hangfire job completes the order `AutoCloseAfterHours` (default 48) after delivery or collection if no problem was reported, and notifies the customer.
- An unpaid order the customer no longer wants is closed through **cancel** (no fee when nothing was paid); unpaid orders also expire automatically.

**Pay and make transactions**
- A customer pays at checkout, and later can **pay the outstanding balance**, **retry a failed payment** (a new idempotent attempt) or **upload bank-transfer proof** for review.
- Payment methods are set per tenant: card or gateway, bank transfer, and **store credit (wallet)** when enabled.
- **Transactions** are payments, refunds, and wallet credits or debits. Each has a status (Pending, Successful, Failed, Under review, Refunded), reference, amount, date, linked order and a downloadable **receipt**, shown in one filterable history.
- **Store credit (wallet)** is per tenant, behind a feature flag, credited by refund-to-credit, staff goodwill credit or optional top-up, and can never be used or moved across tenants.
- Money rules from E11 apply: amount paid is always derived from confirmed payments; customers can never edit amounts or statuses; every action is idempotent and audited.

**Dashboard rule:** an order placed on the storefront (including one the visitor started before signing in) appears on that customer's dashboard immediately with status and payment details. Staff-created orders appear once the customer record is linked to the account (A5b).

---

## A9. Assumptions (use these defaults; do not ask)

- Currency NGN; VAT optional per tenant (default 7.5%, tax-inclusive prices configurable).
- Phone numbers are Nigerian format by default (E.164 stored), but not hard-coded.
- Time zone Africa/Lagos by default per tenant.
- Order numbers are human-friendly and per-tenant sequential (for example `CC-2026-000123`, prefix configurable).
- Each product has a **lead time** (hours) and each branch a **daily production capacity** (in "production units"; each product/variant consumes a configurable number of units). Date and time-slot selection on the storefront must respect lead time, capacity, holidays and branch opening hours.
- Delivery fee comes from **delivery zones** (per branch, zone-based flat fee, optional free-delivery threshold).
- Soft-delete everywhere for business data; hard delete never exposed through the API.
- Images are processed into web-friendly sizes (thumb/medium/large, WebP) on upload.
- The storefront and admin live in **one Next.js app** using route groups; the admin is served at `/admin` on the tenant's own domain. Platform admin and the customer "My Cake Shops" hub are served at a separate platform host.
- **Visitors can browse, configure and add to cart without an account; sign-in or registration is required to complete the order** (`AllowGuestCheckout`, default off). Customers sign in with email or phone plus password, or a one-time code (OTP); social login (Google) is optional.
- One customer account can join many tenants (A5b); all tenant-specific data stays per tenant.
- "Close order" means the customer **confirming receipt** (A8c). Defaults: cancellation cut-off 24 hours before the requested date/time; auto-close 48 hours after delivery or collection; store credit disabled until the tenant enables it.

## A10. Master tenant and local development environment

- **Master tenant:** one tenant is flagged `IsMaster`. It owns the platform console and the platform users (Super Admin, Platform Support). In development its domain is **`localhost`**. Only the master host can reach `/platform/**`; tenant hosts refuse those routes. The master host's landing page is the **Super Admin login page**, which leads to the `/platform` dashboard (tenants, domains, plans and feature flags, platform users, impersonation, audit logs, system health, settings). Phase 4b builds a minimal console (login, dashboard, tenants, domains); Phase 6 completes the rest. Tenant staff accounts cannot sign in on the master host; the customer hub stays at `/hub`.
- **Tenant domains in development:** sub-domains of `localhost`: **`xyz.localhost`** (XYZ Cakes & Pastries) and **`abc.localhost`** (ABC Bakery & Confectionery). Host matching ignores the port and letter case. `*.localhost` resolves to 127.0.0.1 in current Chrome, Edge and Firefox; otherwise add hosts-file entries. Session cookies are host-only so sessions never cross hosts.
- **Tenant landing page:** the e-commerce storefront showing that tenant's categories and all of its products (D2, D4).
- **Local stack:** SQL Server in Docker (`db`, port 1433, database `CakeShop`), API on `http://localhost:5080` with Swagger at `/swagger`, web app on `http://localhost:3000`.
- **Configuration visibility:** `appsettings.json` and `appsettings.Development.json` show every setting with a dev value. Real secrets never go in them (user-secrets, environment variables or a vault). `docs/CONFIGURATION.md` explains each key.
- **Demo data:** seeding runs only in Development, is idempotent, and creates the master tenant, the two demo tenants, branches, categories, products with options, users for every role, and orders in every status. All test emails end in `.test`.
- **Credentials:** `TESTCREDENTIALS.md` lists every test login and is kept in sync with the seed. Development only; never deploy it.
- **Story coverage:** `docs/USER_STORY_COVERAGE.md` records, per user story, whether an automated walkthrough passes, fails or is not yet built. Failures are listed honestly.
- Delivered by **Phase 4b** (`docs/phases/phase-4b-local-environment-and-demo-tenants.md`), after Phase 4 and before Phase 5. Phases 5 and 6 extend the seed, credentials and coverage files.

---

# PART B — DATABASE (MSSQL) DESIGN

Use EF Core code-first with `IEntityTypeConfiguration<T>` classes. Conventions: `Guid` primary keys (sequential GUID or `NEWSEQUENTIALID()`), `TenantId` on all tenant-owned tables (indexed, first column in composite indexes), audit columns (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`), soft delete (`IsDeleted`, `DeletedAt`), `RowVersion` (concurrency token) on `Orders`, `Payments`, `Products`, `Stock`.

### B1. Platform
`Tenants` (Id, Name, Slug, Status, **IsMaster (exactly one master tenant owns the platform console, A10)**, PlanId, TimeZone, Currency, CreatedAt…) · `TenantDomains` (TenantId, Host unique globally, IsPrimary, IsVerified, SslStatus) · `TenantSettings` (TenantId, Key, Value/JSON) · `TenantTheme` (logo, colours, fonts, SEO defaults) · `Plans` / `TenantSubscriptions` (optional billing for the SaaS) · `FeatureFlags`.

### B2. Identity & access
`Users` (staff and platform accounts only: Id, TenantId nullable for platform users, Email, Phone, PasswordHash, FullName, IsActive, UserType: Platform|Staff) · `Roles` (TenantId, Name, IsSystem) · `UserRoles` · `Permissions` (code, module) · `RolePermissions` · `UserBranches` · `RefreshTokens` · `LoginAttempts` · **`CustomerAccounts`** (global, not tenant-owned: Id, Email unique, Phone unique nullable, PasswordHash nullable, FullName, EmailVerifiedAt, PhoneVerifiedAt, TwoFactorEnabled, Status, LastLoginAt) · `CustomerLogins` (social/external logins) · `CustomerRefreshTokens` (per tenant session: TenantId, device info, rotation) · `CustomerOtps` · `HubSsoCodes` (single-use handoff: CustomerAccountId, TargetTenantId, ExpiresAt, UsedAt) · **`Customers`** (tenant-owned profile = the membership: TenantId, CustomerAccountId nullable for staff-created/walk-in customers, Name, Phone, Email, Birthday, MarketingConsent, JoinedAt, Status: Active|Left|Blocked, staff-only Notes and Tags; unique `(TenantId, CustomerAccountId)`) · `CustomerAddresses` · `SpecialDates` (birthdays/anniversaries for reminders) · `CustomerNotificationPreferences`.

### B3. Business setup
`Brands` (optional) · `Branches` (Name, Code, Address, Lat/Long, Phone, Email, IsActive, AcceptsPickup, AcceptsDelivery) · `BranchOpeningHours` · `BranchHolidays` (closed dates/blackouts) · `BranchCapacity` (BranchId, Date or weekday default, CapacityUnits) · `DeliveryZones` (Name, Fee, FreeAbove, MinOrder, polygon/areas) · `BranchDeliveryZones` · `TimeSlots` (per branch: start/end, max orders).

### B4. Catalog
`Categories` (TenantId, Name, Slug, ParentId, SortOrder, ImageUrl, IsActive, SeoTitle/Description) · `Products` (Name, Slug, ShortDescription, Description, BasePrice, Sku, LeadTimeHours, ProductionUnits, IsActive, IsFeatured, AllowCustomMessage, MaxMessageLength, AllowReferenceImage, AllergenInfo, BrandId nullable, SEO fields) · **`ProductCategories` (ProductId, CategoryId) — many-to-many: a product maps to one or more categories** · `ProductImages` · `OptionGroups` (per product; Kind: Variety|Colour|Size|Custom, with custom groups such as "Filling" or "Layers" allowed; Type: SingleSelect|MultiSelect; DisplayStyle: Chips|Dropdown|Swatch; IsRequired; SortOrder) · `OptionValues` (GroupId, Label, **ColourHex and SwatchImageUrl for Colour values**, PriceDelta or AbsolutePrice, ProductionUnitsDelta, SortOrder, IsDefault, IsActive) · `OptionValueBranches` (optional: restrict a value to specific branches, for example a size or colour only some branches can make) · `ProductVariants` (optional: explicit SKU/price per combination when needed) · `AddOns` + `ProductAddOns` (for example candles, balloons, card; price, optional stock) · `BranchProducts` (BranchId, ProductId, IsAvailable, PriceOverride) · `ProductTags` · `ProductRelated`.

### B5. Orders, production, collection, delivery
`Carts` / `CartItems` (guest cart by token, user cart; the cart holds one `FulfilmentType` and one `BranchId`, plus the delivery address/zone when delivery; each cart item stores its chosen option values: variety, colour, size) · `Orders` (OrderNumber, CustomerId, **BranchId = the branch the order is routed to; for pickup it is the pickup branch, for delivery it is the dispatching branch**, Channel: Web|Phone|WhatsApp|Instagram|WalkIn, FulfilmentType: Pickup|Delivery, DeliveryZoneId nullable, RequestedDate, TimeSlotId, Status, PaymentStatus, Subtotal, DiscountTotal, DeliveryFee, TaxTotal, GrandTotal, AmountPaid, BalanceDue, CouponId, RecipientName/Phone, DeliveryAddressSnapshot, GiftMessage, Notes, CreatedByUserId nullable, CustomerId (tenant `Customers.Id`), CancelledAt/CancelReason/CancelledBy, ClosedAt/ClosedBy: Customer|System|Staff, AutoCloseAt, HasOpenIssue) · `OrderItems` (ProductId, name snapshot, quantity, unit price snapshot, line total, MessageOnCake, DesignNotes) · `OrderItemOptions` (snapshot of chosen option values and price) · `OrderItemAddOns` · `OrderAttachments` (reference images) · `OrderStatusHistory` · `OrderNotes` (internal/customer-visible) · `OrderCancellationRequests` (OrderId, RequestedByCustomerId, Reason, QuotedRefund, QuotedFee, Status: Pending|Approved|Rejected, DecidedBy, DecidedAt, DecisionNote) · `OrderIssueReports` (OrderId, Type: Wrong|Damaged|Late|Other, Description, Photos, Status, link to Complaints) · `OrderChangeRequests` (OrderId, RequestedByCustomerId, Details, Status, DecidedBy) · `ProductionTickets` (OrderItemId, BranchId, AssignedToUserId, DueAt, Status, Priority) · `ProductionStatusHistory` · `CollectionRecords` (OrderId, CheckedByUserId, ChecklistJson, Result: Passed|Failed, SignedOutAt, SlipPrintedAt, Notes) · `Deliveries` (OrderId, ZoneId, RiderUserId, Status, ScheduledAt, DeliveredAt, ProofUrl/OTP, FailureReason) · `DeliveryStatusHistory`.

### B6. Payments & finance
`Payments` (OrderId nullable for wallet top-ups, CustomerId, Method: Gateway|BankTransfer|Cash|POS|Wallet, Provider, Reference, Amount, Status, ReceivedByUserId, ConfirmedByUserId, ProofUrl) · `PaymentTransactions` (raw gateway events, idempotency key) · `Refunds` (PaymentId, Amount, Reason, Status, RequestedBy, ApprovedBy) · `Receipts` / `Invoices` · `WalletAccounts` (per tenant customer store credit; feature-flagged) · `WalletTransactions` (Credit|Debit, Reason: RefundToCredit|GoodwillCredit|TopUp|OrderPayment|Adjustment, Amount, BalanceAfter, Reference, link to Order/Refund/Payment) · `BankAccounts` (for transfer instructions and reconciliation) · `ExpenseCategories` · `Expenses` (BranchId, Category, Amount, Date, Vendor, Receipt, ApprovedBy) · `CashUps` (BranchId, Date, Expected, Counted, Variance, ClosedBy, ApprovedBy) · `LedgerAccounts` (light chart of accounts) · `LedgerEntries` (double-entry lines linked to Order/Payment/Expense/Refund) · `TaxRates` · `Coupons` · `CouponRedemptions`.

### B7. Inventory
`Suppliers` · `Ingredients` (Unit, ReorderLevel, Cost) · `IngredientStock` (BranchId, IngredientId, Quantity) · `StockMovements` (type: Purchase|Production|Transfer|Wastage|Adjustment, quantity, reference) · `Recipes` / `RecipeLines` (product or option value → ingredients per production unit) · `PurchaseOrders` / `PurchaseOrderLines` · `StockTransfers` / `StockTransferLines` · `WastageRecords` · `StockCounts`.

### B8. Engagement & system
`Reviews` (ProductId, OrderId, CustomerId, Rating, Comment, Status: Pending|Approved|Rejected, Reply) · `Complaints` / `Tickets` · `NotificationTemplates` · `NotificationLogs` · `Banners` · `CmsPages` · `Faqs` · `BlogPosts` · `AuditLogs` (TenantId, UserId, Action, Entity, EntityId, Before/After JSON, IP, At) · `FileAssets` · `Sequences` (per-tenant order number counters, concurrency-safe).

### B9. Required indexes and constraints (examples)
- `Products (TenantId, Slug)` unique; `Categories (TenantId, Slug)` unique; `Orders (TenantId, OrderNumber)` unique.
- `Products (TenantId, IsActive, BasePrice)` and `ProductCategories (CategoryId, ProductId)` for fast filter by category and price.
- `Orders (TenantId, BranchId, Status, RequestedDate)`; `ProductionTickets (TenantId, BranchId, Status, DueAt)`.
- Filtered unique index on `TenantDomains.Host` where not deleted.
- `CustomerAccounts (Email)` unique; `CustomerAccounts (Phone)` unique filtered where not null; `Customers (TenantId, CustomerAccountId)` unique filtered where not null.
- Dashboard queries: `Orders (TenantId, CustomerId, Status, CreatedAt)`, `Payments (TenantId, CustomerId, CreatedAt)`, `WalletTransactions (TenantId, CustomerId, CreatedAt)`.
- Seed: permissions, default roles per new tenant, sample categories/products, sample branches, one demo tenant.

---

# PART C — API DESIGN (`/api/v1`)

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

---

# PART D — FRONTEND (Next.js) DESIGN

### D1. Structure
One Next.js App Router project with route groups:
```
app/
  (storefront)/           # public site, SSR/ISR for SEO, themed per tenant
  (admin)/admin/          # staff back-office, role-aware navigation
  (platform)/platform/    # super-admin console (separate host)
  (hub)/hub/              # customer "My Cake Shops" hub and account settings (platform host)
middleware.ts             # resolves tenant from host, sets header for API calls, route guards
lib/api/                  # typed API client (OpenAPI-generated types), server and client fetchers
lib/tenant/               # tenant config loader, theme to CSS variables
components/ui/            # shadcn/ui primitives
features/<module>/        # components, hooks, schemas per module
```
- Server Components fetch storefront data with tenant forwarding header; cache with tags and revalidate on catalog changes (revalidation webhook from API).
- Admin uses client-side TanStack Query with JWT in httpOnly cookies (BFF-style route handlers for refresh), permission-aware menus and route guards (`<Can permission="orders.confirm-payment">`).
- **Customer sessions** use httpOnly cookies scoped to the tenant domain, set and refreshed through BFF route handlers; the cart token is a separate httpOnly cookie. A route guard on `/account/**` redirects visitors to sign-in with a `returnTo` parameter, and the storefront header switches between "Sign in" and the customer menu (My account, Orders, Transactions, My Cake Shops when the customer has more than one membership, Sign out).
- Fully responsive; **storefront mobile-first**; the customer dashboard is mobile-first too; the rider view and production view are tablet/phone-first.
- Accessibility (WCAG AA), image optimisation (`next/image`), SEO (metadata API, JSON-LD `Product`, sitemap and robots per tenant), analytics hooks.

### D2. Storefront pages
- `/` — hero banners, featured categories, best sellers, promotions, testimonials, delivery info.
- `/shop` and `/category/[slug]` — product grid with **filter sidebar (multi-select categories, price range slider)**, sorting, search, pagination or infinite scroll, filter state in the URL query string.
- **`/product/[slug]` — product details page:** image gallery; **variety, colour and size selectors** (option groups render as radio chips, dropdowns or **colour swatches**; required groups validated; the gallery image can switch with the chosen colour/variety when an image is mapped to it); live price update; add-ons; message on cake (with character limit); optional reference-image upload; **fulfilment selector: "Pickup" or "Delivery by rider"**, then a **branch picker** (pickup: choose the branch to collect from; delivery: enter address, see fee, and choose which eligible branch the order goes to); **delivery-date + time-slot picker** for that branch that respects lead time and capacity; quantity; add to cart; allergens and care info; reviews; related products. Changing the branch or fulfilment type refreshes price and availability.
- `/cart`, `/checkout` (**visitors sign in or register inline without losing the cart (D2b)**; **pickup vs delivery by rider; pickup-branch picker or delivery address plus dispatching-branch picker**; zone fee; date and slot; coupon; payment method; order notes; summary showing "PICKUP at [branch]" or "DELIVERY from [branch]"), `/checkout/success`, `/checkout/failed`.
- `/login`, `/register`, `/forgot-password`, `/join` (customer auth, themed per tenant; the same forms appear inline at checkout), `/account/**` (customer dashboard, see D2c), `/track-order` (public status lookup), `/pages/[slug]`, `/faq`, `/contact`, `/blog`.

### D2b. Visitor-to-customer flow (a visitor places an order and signs in before completing it)
1. The visitor lands on the tenant's home page (tenant resolved from the domain), browses and filters, opens a product, chooses variety, colour, size, fulfilment (pickup or delivery) and branch, date and slot, adds a message, and adds to cart. The cart is stored server-side under the cart token, survives refresh and browser close (30 days), and shows in the header.
2. At **Checkout** an **auth gate** appears: "Sign in or create an account to complete your order", with the order summary beside it so the visitor sees nothing is lost. Tabs: **Sign in** (email or phone with password, or one-time code), **Create account** (name, email, phone, password or OTP), optional "Continue with Google". If the email already has an account from another cake business, signing in shows a **"Join [Business]"** confirmation (A5b).
3. After authentication the cart is merged (`POST /store/cart/merge`). If the customer already had a saved cart with a different branch or fulfilment type, ask which one to keep. Prices, availability, capacity and slots are re-validated with a visible notice for any change, and the customer **returns to the exact checkout step** (`returnTo` preserved).
4. The customer confirms the address, applies a coupon and pays (card, bank transfer, deposit, store credit when enabled). The order is created and the success page links to **"View in your dashboard"**.
5. The order appears immediately in `/account/orders` with status, payment and fulfilment details. Notifications (email first) point back to `/account/orders/[id]`.
6. If `AllowGuestCheckout` is enabled, "Continue as guest" is also offered. A guest can later create an account and, after verifying the same email or phone, see those orders on the dashboard (linking rule in A5b).

### D2c. Customer dashboard (`/account`)
- **Overview (`/account`):** greeting; summary cards (active orders, next pickup/delivery date, outstanding balance, store credit when enabled); active orders with live status chips; quick actions (**Place new order** to `/shop`, **Track an order**, **Reorder last order**, **View transactions**); recent transactions; upcoming special dates ("Mum's birthday in 5 days: order a cake").
- **My orders (`/account/orders`):** tabs Active, Completed, Cancelled, All; search by order number; filters by status, date range and fulfilment type. Each row shows order number, date, item thumbnail, "PICKUP at [branch]" or "DELIVERY from [branch]", requested date and time, customer-facing status chip (A8c), payment status and total, plus row actions from `availableActions`.
- **Order details (`/account/orders/[id]`):**
  - Header with order number, status and the primary action.
  - **Status timeline** (placed, paid, confirmed, being prepared, ready, on the way, delivered, completed) with timestamps, updating live.
  - **Items** with chosen variety, colour and size, add-ons, message on cake and reference images.
  - **Fulfilment panel:** for pickup, the branch address, hours, phone, map link and a pickup code or QR; for delivery, the address, dispatching branch, and rider name, phone and ETA once out for delivery.
  - **Payment panel:** totals, deposit paid, **balance due with a "Pay balance" button**, payment attempts and statuses, and "Upload proof" for bank transfers.
  - **Documents:** invoice and receipts.
  - **Actions** (rendered only when present in `availableActions`): Track, **Cancel** (shows the cancellation quote and policy first) or **Request cancellation**, Request change, **Confirm receipt & close**, **Report a problem**, Reorder, Leave a review.
  - A support thread linked to the order.
- **Track (`/track-order` and the order detail):** live status with notifications; public lookup by order number plus phone or email shows status only, with no address or payment details.
- **Transactions (`/account/transactions`):** one history of payments, refunds and store-credit entries with filters (type, status, date range, order). Columns: date, reference, linked order, method, amount (credits and debits signed), status. A detail drawer offers receipt download; pending bank transfers show "Upload proof" and verification status; a summary shows total paid, refunded and outstanding. `/account/wallet` appears when store credit is enabled.
- **Other pages:** `/account/addresses`, `/account/special-dates`, `/account/reviews`, `/account/support`, `/account/notifications` (preferences), `/account/profile` (identity and security; changes are marked "applies to every cake shop you use"), `/account/privacy` (export data, leave this business).
- **Hub (`/hub`, platform host):** "My Cake Shops" cards for each membership with SSO links, plus account-level settings.
- States: empty states ("No orders yet, start your first order"), loading skeletons and error states on every page.

### D3. Admin screens (by module)
Dashboard (role-specific widgets) · Orders (kanban plus table, filters by branch/status/date/channel, order detail with timeline, payments, notes, attachments, print slip) · **Assisted Order Entry** (fast phone/WhatsApp/walk-in order form with customer lookup) · Production board (per branch, by date; ticket cards) and printable **Daily Bake Sheet** · Collection screen (checklist, print slip, sign-out) · Logistics board (assign riders, route list, statuses) · Rider mobile view · Catalog (categories tree with drag-sort, product editor with tabs: General, Pricing & Options, Images, Categories, Branch availability, SEO) · Inventory · Finance (payments inbox, reconciliation, expenses, cash-up, ledger, refunds) · Reports · Customers (profile, orders, transactions, store credit) · Cancellation requests and issue reports queue · Promotions · Reviews · CMS · Users/Roles · Settings · Audit log.

### D4. Landing pages by host
- **Master host (`localhost`):** `/` is the Super Admin login page only. After login: `/platform` dashboard with navigation (Dashboard, Tenants, Domains, Plans & feature flags, Platform users, Impersonation, Audit logs, System health, Settings), permission-aware (Support is read-mostly). Phase 4b builds the login, dashboard, tenants and domains; the other items show "Coming in Phase 6" until that phase. `/hub` stays available for customers (A5b).
- **Tenant hosts (`xyz.localhost`, `abc.localhost`):** `/` is the storefront: tenant logo and colours, category navigation, banners, featured categories, and the product grid listing all of that tenant's products with category and price filters. Staff go to `/admin` and customers to `/account`.
- The Next.js middleware resolves the host, treats `localhost` as the master tenant, forwards `X-Tenant-Host` to the API, and uses host-only cookies.

---

# PART E — MODULE SPECIFICATIONS

Each module lists scope and the key rules the implementation must enforce.

### E1. Platform & Tenant Management
Create tenant (name, slug, owner user, time zone, currency), assign/verify domains, activate/suspend, seed default roles and settings, feature flags per tenant, usage overview, audited impersonation. **Rule:** suspending a tenant blocks storefront checkout and staff login but preserves data.

### E2. Identity, Roles & Permissions
Email/phone login, password policy, optional 2FA (TOTP/OTP) for owner/finance, lockout, refresh-token rotation and revocation, role and permission management, branch assignment, staff invitations by email. **Rule:** permissions are additive; no user may grant permissions they do not hold. Customer authentication is separate (A5b): email or phone with password or OTP, optional social login, verification, lockout and rate limiting, per-tenant sessions with rotating refresh tokens, and single-use SSO codes for the hub handoff.

### E3. Business Setup
Branches (with pickup/delivery capability), opening hours, holidays, delivery zones and fees, time slots, daily capacity, tenant branding, tax settings, order-number format, cut-off rules (for example orders after 4pm count for next-day production). **Rule:** a branch cannot be deactivated while it has open orders.

### E4. Catalog
- **Categories:** hierarchical (parent/child), sortable, active toggle, image, SEO. **Admin can create, edit, reorder, deactivate, and delete (blocked if products exist unless reassigned).**
- **Products:** CRUD, rich description, multiple images, SKU, base price, lead time, production units, allergens, custom message options, active/featured flags.
- **Category mapping:** a product can be mapped to **one or more categories** (multi-select in product editor; bulk map/unmap from a category screen).
- **Options:** product-level option groups of kind **Variety, Colour, Size** or custom (Filling, Layers, Box quantity…) with values and price impact; colour values carry a hex code and/or swatch image; required/optional; single or multi select; defaults; optional image mapped to a value (so the gallery switches with the choice); optional per-branch availability for a value; inactive values hidden from the storefront.
- **Add-ons:** reusable across products.
- **Branch availability and price override** (for example a product sold only at some branches).
- Duplicate product, bulk activate/deactivate, CSV import/export.
- **Rule:** prices and names are **snapshotted** onto order items so later catalog edits never change past orders.

### E5. Storefront
Everything in D2, with server-side filtering by category and price, search, and SEO. **Rule:** the storefront only ever shows products that are active **and** available at the selected branch.

### E6. Cart, Checkout & Customer Accounts
Guest and logged-in carts (merge on login), **one branch and one fulfilment type (pickup or delivery) per cart, following A8b**, price re-validation at checkout and whenever the branch or fulfilment type changes, date/slot validation and soft-reservation of capacity during payment (expires after configurable minutes), address book, coupons, order notes, **sign-in or registration required to complete checkout (inline, cart preserved; guest checkout only when the tenant enables it, in which case an account can be created later and linked by verified email or phone)**, order history and reorder.

### E6b. Customer Portal (Dashboard) & Customer Identity
**Scope:** dashboard overview; place new order; my orders (active and previous, with states and full details); track order; cancel order or request cancellation; close order (confirm receipt); report a problem; request change; reorder; pay balance, retry payment, upload transfer proof; transactions and history with receipts; store credit; addresses and special dates; reviews; support tickets; notifications and preferences; profile and security; privacy (export, leave business); multi-tenant "My Cake Shops" hub with SSO.
**Rules:**
- Every order returned to the customer carries a server-computed **`availableActions`** list (cancel, requestCancellation, requestChange, pay, uploadProof, confirmReceipt, reportIssue, review, reorder, downloadInvoice), derived by `OrderService` from status, payments, cut-offs and tenant policy. The UI only renders what the server allows.
- Ownership policy on every endpoint (A6); foreign resources return 404.
- Customers never change prices, amounts or statuses directly. Every action goes through the order state machine, writes `OrderStatusHistory` and the audit log, and is idempotent (`Idempotency-Key`) with `RowVersion` concurrency checks.
- Every customer action notifies the customer and the order's branch staff.
- The dashboard summary responds in under 200 ms at p95 using the indexes in B9.
- A tenant's dashboard shows only that tenant's data; cross-tenant lookups exist only in the hub and only for the caller's own account (A5b).
- Tenant settings: `AllowGuestCheckout`, `CancellationCutoffHours`, cancellation and refund policy, `AutoCloseAfterHours`, store credit on/off and top-up on/off.

### E7. Order Management
List/search/filter, detail with full timeline, **assisted order creation** (any channel), edit before production starts (with audit and customer notification), cancel with reason and refund workflow, internal notes, attachments, print order slip and invoice, status transitions via the state machine in A8, automatic expiry of unpaid orders, order search by number/phone/name, a **cancellation-request queue** (approve or reject with the refund quote visible and SLA reminders), **customer issue reports** linked to complaints, and **auto-close** of delivered or collected orders after the tenant's window when no issue is open (A8c).

### E8. Production
Auto-generated tickets, **Daily Bake Sheet** (aggregated by product/size/flavour for a branch and date), assignment to bakers/decorators, status updates, priority/urgent flag, on-hold and remake with reasons, capacity view (booked versus available units), reference image and design notes visible on the ticket, optional ingredient deduction through recipes on completion.

### E9. Collection
Collection queue of orders with all tickets `Ready`; checklist generated from order data (size, flavour, message, add-ons, allergens, design, payment balance); pass/fail with reason; **print Order Slip/label** (A5/thermal-friendly print stylesheet with order number, customer, item details, message, fulfilment type, QR/barcode); **sign-out** recording user and time; failed checks return tickets to production.

### E10. Logistics & Delivery
Pickup list and delivery list per branch/day, rider management, assignment (single/batch), status tracking, customer ETA notification, proof of delivery (OTP or photo), failed-delivery handling and reschedule, delivery fee by zone, simple route-order list per rider. **Rule:** logistics sees only orders that passed collection sign-out.

### E11. Payments
Gateway initiation and **webhook verification (signature plus idempotency)**, manual bank-transfer proof upload and confirmation, cash/POS recording, part payment and balance collection, receipts, failed/abandoned payment handling, refunds (full/partial, approval flow). **Rule:** an order's amount paid is always derived from confirmed payments, never edited directly. Customer-initiated payments (pay balance, retry, upload proof, store credit) use the same pipeline and appear in the customer's transaction history. **Store credit (wallet)** is per tenant and feature-flagged, credited by refund-to-credit, staff goodwill credit or optional top-up, and is never usable across tenants.

### E12. Finance
Revenue recognition by order/payment, **expenses** by category and branch with approval, **daily cash-up** per branch (expected versus counted, variance), bank reconciliation view (match transfers to payments), light double-entry **ledger** (sales, tax payable, refunds, expenses, cash/bank), tax summary, outstanding balances, period close/lock, exports (CSV/Excel/PDF).

### E13. Inventory
Ingredients and units, per-branch stock, suppliers, purchase orders and receiving, inter-branch transfers, wastage, stock counts and adjustments, low-stock alerts, recipe-based consumption, ingredient cost to product cost (margin insight).

### E14. Promotions
Coupons (percentage/fixed/free delivery), validity window, usage limits (global/per customer), minimum order, category/product scope, branch scope, auto-apply banners.

### E15. Reviews & Customer Care
Review requests sent after completion, moderation (approve/reject/reply), complaint tickets linked to orders with status and assignee, customer notes, birthday/anniversary reminders.

### E16. Notifications
Event-driven (order placed, payment received/failed, cancellation requested/approved/rejected, refund issued, store credit received, order auto-closed, welcome and joined-business, confirmed, production started, ready, out for delivery, delivered, review request, low stock, birthday), channel preferences, editable templates with placeholders per tenant, delivery log with retry.

### E17. CMS
Banners, static pages, FAQs, blog, footer/header menus, SEO metadata, social links.

### E18. Reports & Dashboards
- **Sales:** by day/week/month, branch, category, product, channel, payment method; average order value; top products and customers.
- **Orders:** pipeline by status, lead-time adherence, cancellations/refunds, late orders.
- **Production:** daily bake sheet, throughput, remakes and reasons, capacity utilisation.
- **Collection/Logistics:** sign-out accuracy (failed checks), delivery success rate, rider performance, delivery times.
- **Finance:** revenue vs expenses, P&L summary, tax, outstanding balances, cash-up variance, refunds.
- **Inventory:** stock valuation, usage, wastage, reorder list.
- **Customers:** new vs returning, retention, lifetime value.
- All reports: date-range and branch filters, export to CSV/Excel/PDF, scheduled email delivery, role-restricted.

### E19. Audit, Settings & System
Immutable audit log, settings, data export, health checks, background job dashboard (restricted), backup/restore guidance.

---

# PART F — USER STORIES BY ROLE

Format: **ID — As a [role], I want [capability], so that [benefit].** Key acceptance criteria (AC) follow the most important stories.

## F1. Platform Super Admin
- **PSA-01** — I want to create a tenant with an owner account so that a new business can be onboarded in minutes. *AC: creates default roles/permissions/settings; owner receives an invite email.*
- **PSA-02** — I want to attach and verify domains to a tenant so that the storefront loads on the business's own domain. *AC: host maps to exactly one tenant; duplicate hosts rejected.*
- **PSA-03** — I want to suspend or reactivate a tenant so that I can enforce billing and policy.
- **PSA-04** — I want to toggle feature flags per tenant (inventory, WhatsApp, loyalty) so that I can offer plans.
- **PSA-05** — I want to impersonate a tenant user for support with a time limit so that I can debug issues. *AC: every action is audit-logged with the impersonator's identity.*
- **PSA-06** — I want platform-wide health and usage views so that I can monitor the service.

## F2. Business Owner / Tenant Admin
- **OWN-01** — I want to configure my brand (logo, colours, banners, contact details) so that the website looks like my business.
- **OWN-02** — I want to create and manage branches with hours, holidays, capacity and delivery zones so that each location operates correctly.
- **OWN-03** — I want to invite staff and assign roles and branches so that people only see what they need. *AC: custom roles with granular permissions supported.*
- **OWN-04** — I want to manage categories and products, mapping each product to one or more categories, so that customers can browse and filter properly. *AC: product editor has a multi-select category field; a category page lists all mapped products.*
- **OWN-05** — I want to define sizes and varieties with price impact per product so that customers pick exactly what they want.
- **OWN-06** — I want a cross-branch dashboard (sales, orders by status, late orders, top products) so that I can monitor the whole business.
- **OWN-07** — I want to compare branches' performance so that I can make staffing and stock decisions.
- **OWN-08** — I want to approve refunds above a threshold so that money leaves only with oversight.
- **OWN-09** — I want to view the audit log so that I can trace who changed what.
- **OWN-10** — I want to configure payment methods, tax, deposit rules, cut-off times, **the customer cancellation and refund policy, the auto-close window, and guest-checkout and store-credit settings** so that the system follows my business rules.

## F3. Finance Manager / Accountant
- **FIN-01** — I want a payments inbox of pending bank transfers with proof attached so that I can confirm or reject them quickly. *AC: confirming updates payment and order status and notifies the customer.*
- **FIN-02** — I want to reconcile payments against bank statements (matched/unmatched) so that books balance.
- **FIN-03** — I want to record and categorise expenses per branch with receipts so that costs are tracked. *AC: approval workflow above a limit.*
- **FIN-04** — I want to review daily cash-ups per branch and see variances so that shortages are caught early.
- **FIN-05** — I want to approve or reject refunds and see their ledger effect so that records are accurate.
- **FIN-06** — I want revenue, expense, P&L, tax and outstanding-balance reports with export so that I can file and report.
- **FIN-07** — I want to lock a closed period so that historical figures cannot be changed.
- **FIN-08** — I want a ledger view with drill-down to the originating order/payment/expense so that audits are easy.

## F4. Branch Manager
- **BRM-01** — I want to see my branch's orders by status and date so that I can control the day.
- **BRM-02** — I want to set daily capacity and block dates for my branch so that we never over-commit.
- **BRM-03** — I want to set product availability and price overrides for my branch so that offerings match local reality.
- **BRM-04** — I want to manage my branch's staff assignments so that the right people have access.
- **BRM-05** — I want branch-level sales, production, delivery and stock reports so that I can manage performance.
- **BRM-06** — I want to be alerted about late or at-risk orders so that I can intervene.

## F5. Customer Service Agent
- **CSA-01** — I want to create an order on behalf of a customer (phone, WhatsApp, Instagram, walk-in) using a fast form with customer lookup so that all channels live in one system. *AC: selects branch, product options, date/slot respecting capacity; records channel; takes payment or sends a payment link.*
- **CSA-02** — I want to see new web orders appear automatically so that I no longer re-type them into another app.
- **CSA-03** — I want to confirm bank-transfer payments (or flag them for Finance) so that orders move to production.
- **CSA-04** — I want to edit an order before production starts and notify the customer so that last-minute changes are handled. *AC: change is logged; blocked once baking begins unless a manager overrides.*
- **CSA-05** — I want to cancel an order with a reason and trigger a refund request so that cancellations are handled consistently.
- **CSA-06** — I want to add internal and customer-visible notes so that context is never lost between shifts.
- **CSA-07** — I want to search customers and see their order history, addresses and special dates so that I can serve them personally.
- **CSA-08** — I want to moderate reviews and respond to complaints so that customer satisfaction improves.
- **CSA-09** — I want to send a payment link or status update to a customer by email/SMS/WhatsApp so that I can follow up efficiently.
- **CSA-10** — I want a queue of customer cancellation requests, change requests and issue reports, with the refund quote and order state visible, so that I can approve or reject quickly and the customer hears back. *AC: the decision notifies the customer; an approved cancellation creates the refund request and shows in the customer's transactions.*
- **CSA-11** — I want to see a customer's orders, transactions and store credit for my business only, and issue goodwill store credit with a reason, so that I can resolve problems. *AC: never shows the customer's other businesses.*

## F6. Production Manager / Head Baker
- **PRM-01** — I want a Daily Bake Sheet for my branch and date, aggregated by product/size/flavour, so that I can plan baking efficiently.
- **PRM-02** — I want to assign tickets to bakers and decorators so that workload is balanced.
- **PRM-03** — I want to see capacity used versus available by day so that I can negotiate or block overbooked days.
- **PRM-04** — I want to flag tickets as urgent, put them on hold, or order a remake with a reason so that quality and priorities are controlled.
- **PRM-05** — I want to see design notes, messages and reference images on each ticket so that decorators get it right.

## F7. Production Staff (Baker / Decorator)
- **PRS-01** — I want to see only my assigned tickets, sorted by due time, on a phone/tablet so that I know what to make next.
- **PRS-02** — I want to move a ticket through Baking → Cooling → Decorating → Ready with one tap so that progress is visible to everyone. *AC: each step records time and user.*
- **PRS-03** — I want to view the message, size, flavour, allergens and reference image of each cake so that I make exactly what was ordered.
- **PRS-04** — I want to report an issue on a ticket (for example a damaged layer) so that the manager can order a remake.

## F8. Collection Officer
- **COL-01** — I want a queue of orders whose cakes are all Ready so that I can check them in order of due time.
- **COL-02** — I want a checklist generated from the order's information and features (size, flavour, message, add-ons, allergens, balance paid) so that I can verify the physical cake and **avoid mistakes**. *AC: sign-out disabled until all checklist items are ticked or a failure is recorded.*
- **COL-03** — I want to print the Order Slip/label (with QR/barcode) so that logistics and the customer have the correct information. *AC: print layout is clean on A5 and thermal printers; each print is logged.*
- **COL-04** — I want to **sign the cake out** so that there is a clear record of who verified and released it, and when.
- **COL-05** — I want to fail a check with a reason and send the order back to production so that errors never reach the customer.
- **COL-06** — I want to release a pickup order to the customer by verifying order number/OTP and balance cleared so that the right person collects the right cake.

## F9. Logistics Officer (Dispatcher)
- **LOG-01** — I want to see signed-out orders and their status per day, split into pickup and delivery, so that I can plan.
- **LOG-02** — I want to check a cake's current status (and view the printed slip data) before a customer arrives or a rider leaves so that I never promise something not ready.
- **LOG-03** — I want to assign orders to riders singly or in batches by zone so that deliveries are efficient.
- **LOG-04** — I want to track delivery statuses in real time and reschedule failed deliveries so that customers are kept informed.
- **LOG-05** — I want delivery success and timing reports by rider and zone so that I can improve service.

## F10. Dispatch Rider
- **RID-01** — I want a mobile-friendly list of my assigned deliveries with address, phone, items and notes so that I can do my route.
- **RID-02** — I want to mark an order Out for Delivery and Delivered with an OTP or photo proof so that delivery is verifiable.
- **RID-03** — I want to record a failed delivery with a reason so that dispatch can reschedule.

## F11. Store Keeper (Inventory)
- **INV-01** — I want to maintain ingredients and per-branch stock levels so that production never stalls.
- **INV-02** — I want to raise and receive purchase orders so that stock is replenished and costs recorded.
- **INV-03** — I want to transfer stock between branches with sender/receiver confirmation so that shortages are covered.
- **INV-04** — I want to record wastage and stock counts with variance so that losses are visible.
- **INV-05** — I want low-stock alerts so that I reorder in time.

## F12. Marketing / Content Manager
- **MKT-01** — I want to manage banners, pages, FAQs and blog posts so that the website stays fresh.
- **MKT-02** — I want to create coupons with rules (scope, limits, validity) so that I can run campaigns.
- **MKT-03** — I want to feature products and categories on the home page so that I can promote seasonal items.
- **MKT-04** — I want to edit SEO titles/descriptions for products and categories so that we rank better.
- **MKT-05** — I want to see campaign performance (coupon usage, sales uplift) so that I can judge what works.

## F13. Visitor & Customer (storefront journey)
- **CUS-01** — I want to browse cakes and pastries by category so that I can find what I want. *AC: categories are visible in navigation and on the home page.*
- **CUS-02** — I want to **filter products by multiple categories and by price range**, sort, and search so that I can narrow quickly. *AC: filters are combinable, reflected in the URL, shareable, and fast with pagination.*
- **CUS-03** — I want a product page where I can **choose the variety, colour and size** and see the price update immediately so that I know what I'm buying. *AC: colour shows as swatches; required options enforced; add to cart disabled until valid.*
- **CUS-04** — I want to add a message to be written on the cake and upload a reference image so that the cake is personalised.
- **CUS-05** — I want to choose the branch my order goes to, then a date and time slot, and see only valid options (respecting lead time and capacity) so that I never pick an impossible date. *AC: changing the branch refreshes availability, price and slots with a visible notice.*
- **CUS-06** — I want to choose **pickup or delivery by dispatch rider** and see the delivery fee for my area so that there are no surprises.
- **CUS-06a** — As a customer who wants to **pick up**, I want to choose the branch I will collect from and see its address, hours and phone so that I collect from the most convenient location. *AC: only branches that offer pickup and can make every item in my cart are listed.*
- **CUS-06b** — As a customer who wants **delivery**, I want to enter my address, see the fee, and choose which eligible branch the order goes to (or accept the suggested one) so that a rider from that branch delivers it. *AC: only branches serving my delivery zone are listed.*
- **CUS-07** — As a visitor, I want to browse, configure a product and add it to my cart without an account, then **sign in or register at checkout without losing my cart**, so that I only create an account when I am ready to order. *AC: all selections (variety, colour, size, branch, fulfilment, date/slot, message, reference image) survive sign-in; after sign-in I return to the checkout step; an existing account from another cake business can sign in directly and is asked to join this business.*
- **CUS-07a** — I want to pay by card, bank transfer, store credit (where enabled) or a deposit (where required) so that ordering is easy and safe.
- **CUS-08** — I want to apply a coupon code so that I get discounts.
- **CUS-09** — I want email/SMS/WhatsApp updates at key stages (confirmed, in production, ready, out for delivery, delivered) so that I know what's happening.
- **CUS-10** — I want to track my order with my order number and phone/email so that I can see status quickly. *AC: public tracking shows status only (no address or payment details); signed-in customers get full detail on their dashboard.*
- **CUS-11** — I want to save addresses, store birthdays/special dates, and reorder a past cake so that repeat purchases are quick.
- **CUS-12** — I want to leave a review after delivery so that others benefit from my experience.
- **CUS-13** — I want to pay the outstanding balance online before collection so that pickup is smooth.

## F13b. Customer dashboard (signed-in customer)
- **CUD-01** — I want a dashboard when I sign in to a cake business's site showing my active orders, next pickup or delivery, outstanding balances and recent transactions so that I see everything at a glance. *AC: shows only this business's data; loads in under 2 seconds on mobile.*
- **CUD-02** — I want to **make an order** from my dashboard ("Place new order") and see it appear there immediately with its status and payment details, including an order I started as a visitor and completed after signing in. *AC: order appears on the dashboard without a refresh delay after payment or submission.*
- **CUD-03** — I want to see all my **previous and current orders with their states** (Awaiting payment through Completed or Cancelled) and filter by status, date or order number so that I can find any order.
- **CUD-04** — I want an order detail page with the items and chosen variety, colour and size, add-ons, message on cake, branch, pickup or delivery, requested date and time, totals, payments, status timeline and documents so that I know exactly what I ordered.
- **CUD-05** — I want to **track an order** live, with rider name and ETA when it is on the way and a pickup code when it is ready, so that I know when to expect it.
- **CUD-06** — I want to **cancel an order** that has not started production, seeing the refund amount and any fee before I confirm and giving a reason. *AC: instant cancel only while allowed (A8c); the refund appears in my transactions; no cancel option once the cake is ready.*
- **CUD-07** — I want to **request cancellation or a change** once production has started, or a change before it starts, and be told the decision so that I am never left waiting. *AC: the order shows "Cancellation requested" and I am notified on approval or rejection.*
- **CUD-08** — I want to **close an order** by confirming receipt after delivery or collection, or report a problem instead, so that the order is completed or properly escalated. *AC: auto-closes after the tenant's window if no problem is reported; reporting a problem pauses auto-close.*
- **CUD-09** — I want to pay an outstanding balance, retry a failed payment, or upload bank-transfer proof and see its verification status so that my order is not delayed.
- **CUD-10** — I want to **make transactions and see my transaction history**: all payments, refunds and store-credit entries with status, reference, amount, linked order and a downloadable receipt, filterable by type, status, date and order, so that I can account for what I spent.
- **CUD-11** — I want to see and use my store credit where the business enables it, so that refunds can be reused on my next order.
- **CUD-12** — I want to **reorder** a previous order and have price, availability, branch and slots re-checked so that repeat purchases are quick.
- **CUD-13** — I want to manage my addresses, special dates (with reminders) and notification preferences for this business.
- **CUD-14** — I want to review completed orders and see my past reviews.
- **CUD-15** — I want to contact support or raise a complaint linked to an order and follow the conversation.
- **CUD-16** — I want to manage my profile and security (password, email and phone verification, optional 2FA) and be told that identity changes apply to every cake shop I use.
- **CUD-17** — I want to export my data or leave a business so that I control my privacy.

## F13c. Multi-tenant customer
- **CMT-01** — As a customer who already has an account with one cake business, I want to use the **same login on another business's website** so that I do not create a new account each time. *AC: signing in on the new domain shows a "Join [Business]" step; afterwards the dashboard shows only that business's data (empty at first).*
- **CMT-02** — I want a **"My Cake Shops" hub** listing the businesses I have joined, with single sign-on links, so that I can move between them easily. *AC: shows only my memberships; SSO code is single-use, expires in 60 seconds and is bound to the target business.*
- **CMT-03** — I want my orders, transactions, addresses and store credit with one business to be invisible to every other business so that my activity stays private. *AC: covered by the isolation tests in A5b.*
- **CMT-04** — I want to change my name, phone, email or password once and have it apply everywhere, while addresses and preferences stay per business.
- **CMT-05** — I want to leave one business without losing my account or my relationship with other businesses.

## F14. Local environment and demo verification
- **PSA-07** — As a Super Admin, I want the master domain (`localhost`) to open straight onto a login page and then a dashboard with menus for tenants, domains, plans, platform users, impersonation, audit logs and system health, so that I can run the platform from one place. *AC: tenant staff accounts cannot sign in on this host; the page is not a storefront; items built in Phase 6 show "Coming in Phase 6" until then.*
- **PSA-08** — As a Super Admin, I want to create a new tenant with its own sub-domain and have a working storefront and default roles immediately, so that onboarding can be shown end to end.
- **DEV-01** — As a developer, I want to start the database in Docker, run the API and web app with a short set of commands, and see every configuration value in `appsettings.json`, so that nothing is hidden.
- **DEV-02** — As a developer, I want two demo tenants (`xyz.localhost`, `abc.localhost`) with different catalogs and a user for every role in each, listed in `TESTCREDENTIALS.md`, so that I can log in as any role.
- **DEV-03** — As a tester, I want each role to log in and complete its main user stories on the demo tenants, with results recorded in `docs/USER_STORY_COVERAGE.md`, so that I can see what works and what does not.
- **DEV-04** — As a tester, I want to confirm that a staff member or customer of one demo tenant cannot see the other's data, so that tenant isolation is visible in practice.

---

# PART G — NON-FUNCTIONAL REQUIREMENTS

- **Security:** OWASP ASVS L2 mindset; hashed passwords (Argon2/bcrypt via Identity), JWT short-lived plus rotating refresh tokens, CSRF protection for cookie flows, strict CORS, input validation on every endpoint, file-upload validation (type, size, content sniffing, AV hook), webhook signature verification, secrets in environment/Key Vault, no PII in logs, rate limiting (login and OTP attempts per account, IP and tenant), no account-enumeration leaks on sign-in or registration, audit trail for sensitive actions.
- **Tenant safety:** see A5; isolation tests run in CI and block merges on failure. They include the **customer multi-tenant tests in A5b** (cross-tenant token reuse, cross-customer access, SSO code replay, verified-only linking, non-tenant entity allow-list).
- **Performance:** storefront product list under 300 ms server time at p95 for 10k products per tenant; ISR/caching on the storefront; pagination everywhere; indexed filters; no N+1 queries (verify with query logging in tests).
- **Reliability:** idempotent payment handling, retry with backoff for notifications, health checks, graceful degradation if a notification provider is down.
- **Observability:** structured logs with correlation ID, TenantId, UserId; metrics; error tracking.
- **Data:** soft delete, migrations via CI, seed scripts, daily backups, PII export/delete support (NDPR/GDPR-friendly).
- **DevEx:** Docker Compose (API, SQL Server, Next.js, Mailpit, Azurite), `.env.example`, README with run/seed instructions, Swagger, OpenAPI-generated TS client, linting/formatting, GitHub Actions CI (build, test, lint, migration check).
- **Quality:** unit tests for services (order state machine, pricing, availability, capacity, coupons, payments idempotency), integration tests per controller group, tenant-isolation tests, Playwright e2e for the key journeys (browse → filter → configure → checkout → pay; staff: confirm → produce → collect → deliver).

- **Local environment (Phase 4b):** Docker SQL Server, migrations applied automatically in Development, every setting visible in `appsettings.json` / `appsettings.Development.json` with dev values only (real secrets via user-secrets, environment variables or a vault), `docs/CONFIGURATION.md`, `scripts/dev-up` and `scripts/db-update`. Seeding runs only in Development and is idempotent. `TESTCREDENTIALS.md` is development only and verified by `scripts/verify-credentials`. Walkthrough tests per role are recorded in `docs/USER_STORY_COVERAGE.md`.

---

# PART I — DEFINITION OF DONE (every phase)

- Builds clean with zero warnings treated as errors; migrations apply from scratch.
- All new endpoints are permission-protected, tenant-filtered, documented in Swagger and covered by tests.
- Tenant-isolation tests pass; no `IgnoreQueryFilters` without justification.
- No business logic in controllers; no `DbContext` outside services/infrastructure.
- UI works at mobile and desktop widths; empty, loading and error states present.
- Seed data lets a reviewer log in as each role and complete that role's user stories, including **one customer account that belongs to two demo tenants**, with orders in every status so each customer action can be tried.

- For Phase 4b: the master host (`localhost`) shows the Super Admin login and dashboard, `xyz.localhost` and `abc.localhost` show their own storefronts, every role in each tenant can log in using `TESTCREDENTIALS.md`, `docs/USER_STORY_COVERAGE.md` is honest, and the Swagger page, master tenant and both storefronts were opened and screenshotted.
