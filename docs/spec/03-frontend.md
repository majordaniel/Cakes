# PART D — FRONTEND (Next.js) DESIGN

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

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
