# PART E — MODULE SPECIFICATIONS

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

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
