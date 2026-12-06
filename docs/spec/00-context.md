# PART A — MASTER CONTEXT

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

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
