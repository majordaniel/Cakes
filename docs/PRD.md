# Product Requirements Document (PRD)
## CakeShop Platform: a multi-tenant commerce and operations platform for cake and pastry businesses

| | |
|---|---|
| Version | 1.0 (draft for design kick-off) |
| Date | 2026-11-20 |
| Audience | UI/UX designers (primary), product managers, engineers |
| Purpose | Give a designer everything needed to design the whole system end to end: every surface, every role, every screen, every state. |
| Companion documents | `docs/spec/*` (technical spec), `docs/phases/*` (build phases). This PRD is the design view of that spec. |

### How to read this document
- **Screen IDs** (for example `ST-05`, `OR-02`) are stable. Use them as frame names in your design file and in handoff notes.
- **Priority tags:** **P0** = needed for the first usable release; **P1** = second wave; **P2** = later or optional. They follow the build phases: P0 = foundation, catalog, storefront, cart and checkout, payments, order operations, customer dashboard, finance and reports; P1 = inventory, promotions, reviews, CMS, extra notification channels; P2 = full platform console, hardening, extras. Design everything, but sequence your work by priority.
- **"Must design" states:** every screen needs default, loading, empty, error and (where it applies) no-permission and read-only states. Section 6 defines them once; screens only call out extras.
- Items marked **[Decision]** are open questions listed in section 22.

---

## 1. Product overview

### 1.1 Vision
One platform where any cake and pastry business can run a beautiful online shop and its whole operation: orders, baking, quality checks, delivery, money and reports, across many branches, under its own brand and domain.

### 1.2 The problem
Cake businesses today take orders from a website, phone calls, WhatsApp, Instagram and walk-ins, and then re-type them into an internal tool. Mistakes happen on the cake itself (wrong size, flavour, message or allergen), payments are confirmed by hand against bank statements, deliveries are tracked on paper, and each branch works differently. Customers cannot see where their order is.

### 1.3 The solution
- A **branded e-commerce storefront** per business (a "tenant") where customers choose a cake's variety, colour and size, choose pickup or rider delivery and the branch, pick a date and time slot, and pay.
- A **customer dashboard** where customers track, pay, cancel, close, reorder and review.
- A **staff back-office** with role-specific screens for Customer Service, Production, Collection (the quality gate), Logistics, Riders, Finance, Inventory, Marketing, Branch Managers and Owners.
- A **platform console** for the platform's own Super Admin to create and manage tenants.
- One **customer account** that works across many businesses on the platform.

### 1.4 Business context (the reference business)
The reference business is a confectionery company focused mainly on cakes, with a parent brand and child brands (for example one for appetizers and one for ice cream). Its departments are: Customer Service (takes orders, quotes cost, confirms payments, handles reviews), Baking and Production (bakes and ices), Collection (checks the cake against the order, prints the order slip, signs the cake out), Logistics (takes cakes for delivery, checks cake status before pickup or delivery) and Accounts (balances the books). The platform replaces the re-typing between the website and the internal order app and models each department as a role.

### 1.5 Goals
1. Customers can order a correctly customised cake in under 3 minutes on a phone.
2. Zero re-typing: every order from every channel lives in one system.
3. Fewer wrong cakes: every cake passes a Collection checklist generated from its order.
4. Customers always know where their order is, and can self-serve cancel, pay and close.
5. A new business can be onboarded and branded in minutes by the Super Admin.
6. Owners see all branches, money and performance in one place.

### 1.6 Success metrics (design should make these measurable and improvable)
| Metric | Target direction |
|---|---|
| Storefront visit to checkout start | up |
| Checkout completion rate (including after sign-in gate) | up |
| Time to place an order on mobile | under 3 minutes |
| Failed Collection checks per 100 cakes | down |
| Time from bank-transfer proof upload to confirmation | down |
| Share of order status questions solved by self-service tracking | up |
| Customer cancellations needing staff intervention | down |
| Staff task completion time (assisted order entry, ticket update, sign-out) | down |

### 1.7 Scope
**In scope:** everything in sections 4 to 18: storefront, auth, customer dashboard, customer hub, staff back-office (all roles), platform console, notifications, print documents, system pages.
**Out of scope for design v1:** native mobile apps (responsive web only; rider and production views must work well on phones and tablets), marketplace features across tenants (a customer cannot see products of several tenants in one catalogue), loyalty points [Decision], multi-language [Decision].

### 1.8 Design principles
1. **Order accuracy over speed.** A cake's details (size, flavour, colour, message, allergens, design notes) are the most important data. Show them clearly everywhere they matter and never truncate them silently.
2. **Always show the next action.** Every screen makes the next step obvious: a primary button, a status with a hint, or an empty state with a way forward.
3. **Role-first screens.** Each role sees only the screens and data they need, laid out for their working context (flour on hands, a rider outdoors, a cashier at a desk).
4. **Tenant brand first.** On the storefront, account, auth pages and messages the tenant's brand is the only brand the customer sees. The platform brand never leaks into a tenant's customer experience.
5. **Mobile-first for customers and riders; tablet-first for the kitchen; desktop-first for the office.**
6. **No dead ends.** Every error, empty and blocked state explains what happened and what to do next.
7. **Safe by default.** Money actions, cancellations and permission changes are explicit, confirmed and reversible where possible. Destructive actions say exactly what will happen.
8. **Calm density.** Back-office screens are data-rich but scannable: clear hierarchy, consistent tables, sensible defaults, saved filters.

---

## 2. How the platform is organised (multi-tenancy for designers)

### 2.1 Key concepts
| Concept | Meaning | Design implication |
|---|---|---|
| **Platform** | The product itself, operated by the platform owner. | Has its own neutral brand, used only on the console, hub and system pages. |
| **Master tenant** | A special tenant that hosts the platform console. In development its host is `localhost`. | Its home page is a login page, not a shop. |
| **Tenant** | One business (for example "XYZ Cakes & Pastries"). Has its own domain, brand, catalog, staff, customers, data. | Fully themed; data never mixes with other tenants. |
| **Brand** (optional) | A sub-brand inside one tenant (for example appetizers or ice cream under a parent). | Optional storefront sections and filters; not a separate theme. |
| **Branch** | A physical location of a tenant that bakes, sells and dispatches. | Orders are routed to exactly one branch; many screens filter by branch. |
| **Domain** | The web address of a tenant (for example `xyz.localhost`, or a real domain in production). | Unknown or unverified domains show a system page. |
| **Customer account** | One login for the whole platform (identity only). | The customer signs in separately on each tenant's site (or jumps there from the hub). |
| **Membership** | A customer's relationship with one tenant (addresses, orders, payments, store credit, reviews). | Dashboard data is always for the current tenant only. |
| **Staff user** | A person employed by one tenant with one or more roles and branches. | Sees only their tenant. |

### 2.2 The surfaces (what you are designing)
| # | Surface | Who uses it | Where it lives | Branding | Main devices |
|---|---|---|---|---|---|
| 1 | **Platform console** | Super Admin, Platform Support | Master host: `/` (login) then `/platform` | Platform brand | Desktop |
| 2 | **Customer hub ("My Cake Shops")** | Customers with accounts at several tenants | Master host: `/hub` | Platform brand | Mobile and desktop |
| 3 | **Tenant storefront** | Visitors and customers | Tenant host: `/` and its pages | Tenant brand (white-label) | Mobile first |
| 4 | **Customer auth pages** | Visitors becoming customers | Tenant host: `/login`, `/register`, `/forgot-password`, `/join` (also inline at checkout) | Tenant brand | Mobile first |
| 5 | **Customer dashboard** | Signed-in customers | Tenant host: `/account/**` | Tenant brand | Mobile first |
| 6 | **Staff back-office** | All staff roles | Tenant host: `/admin/**` | Neutral admin UI with tenant logo and accent | Desktop, tablet and phone depending on role |
| 7 | **Messages and printed documents** | Customers and staff | Email, SMS, WhatsApp, paper | Tenant brand | n/a |
| 8 | **System pages** | Anyone | Any host | Platform brand | All |

Development hosts used for mock data: `localhost` (master), `xyz.localhost` (XYZ Cakes & Pastries), `abc.localhost` (ABC Bakery & Confectionery).

### 2.3 Multi-tenant UX rules
1. **No leakage.** Never show another tenant's name, data, customers or counts anywhere. Test every screen with two tenants side by side.
2. **Theme scope.** The tenant theme applies to the storefront, auth pages, customer dashboard, emails and printed documents.
3. **Back-office look.** The back-office uses one consistent neutral UI so staff training transfers. It shows the **tenant's logo and name** top-left and may use the tenant's primary colour as an accent (active menu item, primary buttons) as long as contrast rules are met.
4. **Branch context.** Staff with several branches get a **branch switcher** in the top bar ("All branches" for Owner and Finance). The current branch is always visible and is remembered.
5. **Impersonation.** When a Super Admin or Support user is acting inside a tenant, a **persistent, non-dismissible banner** in a distinct colour shows "You are acting as [user] in [tenant]. Ends in 28:41" with an **Exit** button. Everything done is audited.
6. **Customers across tenants.** One login, per-tenant data. Wording must make the scope obvious: "Applies to every cake shop you use" (name, email, phone, password) versus "Applies to XYZ only" (addresses, preferences, store credit).
7. **Sessions are per host.** Signing in on one tenant does not sign the customer in on another. The hub offers one-tap single sign-on to each business.
8. **Suspended or missing tenants.** A suspended tenant's storefront shows a friendly unavailable page; an unmapped domain shows a "this shop isn't set up" page. Staff of a suspended tenant cannot sign in and see an explanatory message.
9. **Theming safety.** A tenant can change colours, fonts, logos and banners, but cannot break accessibility: the theme editor must check contrast and refuse or auto-correct failing combinations.
10. **Identity of the platform.** The platform's own brand appears only on the console, hub, system pages and a small optional "Powered by" footer link on storefronts [Decision].

### 2.4 Theming model
| Tenant can customise | Fixed by the design system |
|---|---|
| Logo (light and dark backgrounds), favicon | Layout structure and grid |
| Primary, secondary and accent colours (with contrast checks) | Spacing scale, component anatomy, interaction behaviour |
| Heading and body fonts from a curated list | Icon set |
| Button style (corner radius: sharp, soft, pill) | Status colours (success, warning, danger, info) |
| Hero banners and home page sections order | Accessibility rules |
| Footer text, social links, contact details, policies | Form patterns and validation |
| Product imagery (uploaded) | Table, kanban and dashboard patterns |

**Deliverable:** a token-based theme (colour roles, type, radius) and two worked sample themes for the demo tenants: **XYZ** (warm, celebratory: blush pink, cream, chocolate brown) and **ABC** (confident, classic: deep green, gold, off-white). The two storefronts must look clearly different with the same components.

---

## 3. Users and personas

### 3.1 Platform roles
| Role | Context and goals | Key surfaces |
|---|---|---|
| **Super Admin** | Platform owner's operator. Creates tenants, attaches domains, manages plans and feature flags, supports tenants, watches system health. Desktop. Wants speed and zero mistakes (suspending the wrong tenant is costly). | Platform console |
| **Platform Support** | Read-mostly helper. Investigates issues through audited, time-boxed impersonation. | Platform console (restricted), impersonation |

### 3.2 Tenant staff roles
| Role | Persona and context | Goals | Frustrations to design away | Device |
|---|---|---|---|---|
| **Business Owner / Tenant Admin** | "Mrs Okafor" runs three branches. Checks numbers on her phone in the morning and sets up the business on a laptop. | Brand the shop, set branches, staff, catalog and rules; see all branches; approve big refunds | Cannot compare branches; unclear who changed what | Desktop and phone |
| **Finance Manager (Accounts)** | "Chioma" balances the books. | Confirm bank transfers, reconcile, approve refunds and expenses, close periods, export | Hunting for proofs; mismatched totals | Desktop |
| **Branch Manager** | "Emeka" runs one branch day to day. | See today's orders, set capacity, block dates, manage branch staff, watch late orders | Overbooking; surprises | Desktop and tablet |
| **Customer Service Agent** | "Bola" handles phone, WhatsApp and web orders all day. | Create assisted orders fast, confirm payments, edit orders, answer customers | Re-typing; slow forms; losing context between shifts | Desktop |
| **Production Manager / Head Baker** | "Chef Ngozi" plans the day. | Daily bake sheet, assign work, see capacity, handle remakes | Missing design notes; last-minute changes | Tablet and desktop |
| **Production Staff (Baker, Decorator)** | "Sade" works with flour on her hands. | See my tickets, tap to advance status, read the message and design | Small buttons; dense screens | Tablet and phone, large touch targets |
| **Collection Officer** | "Ifeanyi" is the final quality gate. | Verify the physical cake against the order, print the slip, sign out | Missing details; printing problems | Desktop with printer, tablet |
| **Logistics Officer (Dispatcher)** | "Kunle" plans pickups and deliveries. | See signed-out cakes, assign riders, check status, reschedule | Not knowing if a cake is ready | Desktop and tablet |
| **Dispatch Rider** | "Musa" is outdoors with a phone and patchy network. | My deliveries, address, customer phone, mark delivered with proof | Small text, heavy pages, losing connection | Phone only |
| **Store Keeper** | "Hauwa" manages ingredients. | Stock per branch, purchase orders, transfers, wastage, counts | Manual counts; no alerts | Desktop and tablet |
| **Marketing / Content Manager** | "Femi" runs promotions and content. | Banners, pages, FAQs, blog, coupons, SEO, review moderation | Needing a developer for content | Desktop |

### 3.3 Customer roles
| Role | Persona and context | Goals |
|---|---|---|
| **Visitor** | "Ada" is on her phone, ordering a birthday cake for a colleague tomorrow. | Find a cake, choose size and colour, choose pickup or delivery, get it on time without creating friction. |
| **Customer** | "Tunde" orders often and uses two different cake shops with one login. | Track orders, pay balances, cancel if plans change, reorder, keep addresses and special dates, see transaction history. |
| **Guest** (only if a tenant enables guest checkout) | Orders once without an account. | Quick checkout; can later create an account and see the order. |

---

## 4. Sitemap and route map

### 4.1 Platform console (master host)
```
/                       Super Admin login (landing page, no shop)
/platform               Dashboard
/platform/tenants       Tenants list
/platform/tenants/new   Create tenant (wizard)
/platform/tenants/:id   Tenant detail (Overview, Domains, Plan & flags, Owner, Usage, Activity, Danger zone)
/platform/domains       Domains (all tenants)
/platform/plans         Plans
/platform/feature-flags Feature flags
/platform/users         Platform users
/platform/impersonation Impersonation sessions
/platform/audit-logs    Audit logs
/platform/health        System health
/platform/settings      Platform settings
/platform/account       My account and security
/hub/**                 Customer hub (see 4.2)
```

### 4.2 Customer hub (master host)
```
/hub/login              Customer sign in
/hub                    My Cake Shops
/hub/account            Account settings (identity, security, delete account)
```

### 4.3 Tenant storefront and auth (tenant host)
```
/                           Home
/shop                       All products (filters)
/category/:slug             Category listing (filters)
/product/:slug              Product details
/cart                       Cart
/checkout                   Checkout (sign-in gate, details, payment, review)
/checkout/success           Order placed
/checkout/failed            Payment failed
/checkout/pending           Awaiting bank transfer confirmation
/track-order                Public order tracking
/pages/:slug                CMS pages (About, Policies, Contact, etc.)
/faq  /contact  /blog  /blog/:slug
/login  /register  /forgot-password  /reset-password  /verify  /join
```

### 4.4 Customer dashboard (tenant host)
```
/account                    Overview
/account/orders             My orders
/account/orders/:id         Order detail
/account/transactions       Transactions
/account/wallet             Store credit (if enabled)
/account/addresses
/account/special-dates
/account/reviews
/account/support            Support tickets (and /account/support/:id)
/account/notifications      Notification centre and preferences
/account/profile            Profile and security
/account/privacy            Export data, leave this business
```

### 4.5 Staff back-office (tenant host, `/admin`)
```
/admin/login (and forgot password, 2FA, accept invitation)
/admin                              Role-specific dashboard
/admin/orders  /orders/:id  /orders/new (assisted order)
/admin/payments                     Payments inbox
/admin/requests                     Cancellation and change requests, issue reports
/admin/production  /production/sheet  /production/capacity  /production/my-tickets
/admin/collection  /collection/:orderId  /collection/release
/admin/logistics  /logistics/deliveries/:id  /logistics/riders
/admin/rider                        Rider mobile view (my deliveries, detail)
/admin/catalog/categories  /catalog/products  /catalog/products/:id  /catalog/add-ons  /catalog/availability
/admin/inventory/...                Ingredients, stock, suppliers, purchase orders, transfers, wastage, counts, recipes
/admin/finance/...                  Refunds, expenses, cash-ups, ledger, reconciliation, tax, balances, period close
/admin/customers  /customers/:id
/admin/marketing/...                Coupons, banners, pages, FAQs, blog, menus, SEO
/admin/reviews  /admin/care         Reviews moderation, complaints and tickets
/admin/reports/...                  Sales, orders, production, collection and logistics, finance, inventory, customers
/admin/settings/...                 Business profile and branding, branches, hours and holidays, capacity, delivery zones, time slots, payments, tax and order rules, notifications, domains
/admin/people/users  /people/roles  Staff and roles
/admin/audit-log
/admin/account                      My profile, security, notifications
```

---

## 5. Design system requirements

### 5.1 Foundations
- **Grid and layout:** 12-column desktop grid, 8-column tablet, 4-column mobile; 8-pt spacing scale. Storefront max content width about 1280 px; back-office fluid with a fixed left navigation.
- **Breakpoints (guide):** mobile 360 to 599, tablet 600 to 1023, desktop 1024 and up, wide 1440 and up. Design mobile first for storefront, dashboard, auth, rider and production staff views.
- **Typography:** a type scale with display, headings, body, small, caption and numeric (tabular figures for money and tables). Storefront fonts follow the tenant theme; back-office uses one neutral sans-serif.
- **Colour roles (not fixed hues):** background, surface, text, muted text, border, primary, secondary, accent, and semantic **success, warning, danger, info, neutral, attention**. Light theme required. Dark theme for the back-office is **P2 [Decision]**.
- **Elevation and shape:** a small set of shadow levels and radii (radius is tenant-tunable on buttons only).
- **Motion:** subtle, purposeful (state changes, drawers, toasts); respect "reduce motion".
- **Iconography:** one consistent line icon set; every icon-only button has a label or tooltip.
- **Imagery:** cake and pastry photography. Define aspect ratios (product card 4:5 or 1:1, hero 16:9 and 4:5 on mobile, gallery 1:1), safe crop zones, a placeholder for missing images, and a style guide for tenants uploading photos.
- **Illustration:** a small set of friendly empty-state illustrations (no orders, empty cart, no results, all caught up).

### 5.2 Component library (design every component with all states)
| Group | Components |
|---|---|
| Actions | Primary, secondary, tertiary, destructive, icon, split and menu buttons; links; floating and sticky action bars (mobile "Add to cart") |
| Inputs | Text, textarea with counter, password with strength, phone (country selector, default Nigeria +234), OTP boxes, search with suggestions, number stepper, currency input, select, multi-select with chips, combobox with async search, date, time, **date and time-slot picker**, date range, file and image upload (drag and drop, progress, preview, error), colour picker, toggle, checkbox, radio, segmented control |
| Product choice | **Option chips**, **colour swatches** (hex and image), dropdown options, add-on checkbox cards, price delta labels, quantity stepper, message-on-cake field with limit |
| Commerce | Product card, price (from, sale, delta), cart line item, price breakdown, coupon field, **branch picker card** (name, address, hours, distance, next available date), **fulfilment toggle** (Pickup / Delivery), delivery fee and zone message, payment method cards, order summary |
| Status | **Status chip**, payment chip, timeline (vertical and horizontal), progress stepper, SLA or due badge, urgent flag, "live" pulse |
| Data display | Data table (sortable, filterable, column picker, row actions, bulk actions, sticky header, pagination, density), card list for mobile, kanban board and cards, description list, key-value panels, avatar and user chip, tags, KPI tile, sparkline, charts (line, bar, stacked bar, donut, heatmap), calendar and capacity heatmap |
| Feedback | Toast, inline alert (info, success, warning, error), banner (system, impersonation), tooltip, popover, modal, drawer, confirmation dialog (with typed confirmation for dangerous actions), skeleton, spinner, progress bar |
| Navigation | Storefront header with mega menu, footer, breadcrumbs, tabs, pagination, stepper, side navigation (collapsible), top bar with branch switcher, search and notifications, user menu, command palette (P2) |
| Content | Rich-text editor (headings, lists, links, images), image gallery, carousel, accordion, FAQ list, testimonial card, banner block |
| Print | Order slip (A5 and thermal), invoice, receipt, bake sheet, route list, purchase order, stock transfer note, cash-up report (see section 16) |
| Special | Drag-and-drop tree and list ordering, zone editor (list and map), permission matrix editor, theme editor with live preview, QR and barcode display |

### 5.3 Accessibility (WCAG 2.2 AA, required)
- Contrast: text 4.5:1, large text and UI 3:1, including tenant themes (enforced by the theme editor).
- Fully keyboard operable with visible focus; logical focus order; focus trapped in modals and returned on close.
- Screen reader names, roles and live regions for toasts, status changes and form errors; never use colour alone for status (chip + text + icon).
- Touch targets at least 44 by 44 px (at least 56 px for baker and rider primary actions).
- Forms: labels always visible, errors next to fields and summarised at the top, errors describe the fix.
- Respect reduced motion and text scaling to 200 percent without loss of content.
- Alt text for product images (tenant-supplied) with sensible defaults.

### 5.4 Content and voice
- Friendly, clear, short. Tenant storefront copy uses the tenant's voice (configurable); platform and back-office copy is neutral and precise.
- Currency: Nigerian Naira by default shown as **₦12,500** (tenant currency configurable); dates like **Sat, 15 Nov 2026**; 12-hour time like **2:30 PM**; tenant time zone (default Africa/Lagos). Phone numbers shown in national format, stored internationally.
- Never blame the user in errors. Say what happened and what to do.

---

## 6. Global UX patterns (apply everywhere)

### 6.1 Required screen states
| State | Requirement |
|---|---|
| Default | Populated, realistic data (use the sample data in Appendix D). |
| Loading | Skeletons that match the final layout; spinners only for short actions. Never block the whole page for a partial load. |
| Empty | Illustration, one-line explanation, primary action ("Place your first order"), and a hint if filters caused the emptiness ("No orders match these filters. Clear filters"). |
| Error | What failed, whether data is safe, a retry action, and a support route. Distinguish network errors, server errors and validation errors. |
| No permission | Hidden if the user would never have it; disabled with a reason tooltip if it exists but is blocked by state ("Cannot cancel: production has started"). |
| Read-only | For locked records (closed financial period, completed orders) with a clear "why" note. |
| Offline or slow network | Rider and production views show a connection banner and queue actions with clear sync status [Decision: offline support level]. |
| Conflict | When another person changed the same record: show who and when, and offer reload or review the differences. |

### 6.2 Navigation patterns
- **Storefront:** sticky header (logo, category mega menu, search, location and fulfilment indicator, account, cart with count), footer (branches, contact, social, policy links, payment icons). Mobile: hamburger drawer, bottom sticky "Add to cart" on product pages.
- **Customer dashboard:** top navigation on desktop with a sidebar of account sections; bottom tab bar on mobile (Home, Orders, Transactions, Account) with the rest under "More".
- **Back-office:** left side navigation grouped by module (collapsible, icons plus labels), top bar with branch switcher, global search (order number, phone, name), notifications bell, user menu. Menu items depend on role (see section 13). Mobile for riders and production staff replaces the sidebar with a simple bottom bar.
- **Breadcrumbs and back links** on every detail screen; detail screens open as full pages for orders and products, and as side drawers for lightweight records (ticket, expense, request).

### 6.3 Lists and tables
- Standard toolbar: search, filters (chips, with active-filter summary), saved views, column picker, density, export, bulk actions (only when rows are selected), pagination (default 25 per page).
- Sort indicators, sticky header, row hover, row click opens detail, row actions menu. Numeric columns right-aligned with tabular figures.
- Mobile: tables become card lists with the two or three most important fields and a status chip.
- Filter state is reflected in the URL so it can be shared and restored.
- Always show **branch** and **fulfilment type** (Pickup or Delivery) in order lists.

### 6.4 Forms
- Single column on mobile; two columns on desktop only for short related fields.
- Inline validation on blur, summary on submit, preserve entered data on error, and warn on leaving with unsaved changes.
- Required fields marked in text ("Required"), not only with an asterisk; optional fields labelled "Optional".
- Money inputs show the currency symbol and format as the user types; phone inputs validate and format; addresses support state, area (LGA), street, landmark and a note for the rider.
- Long forms (product editor, tenant wizard) use steps or tabs with a persistent save bar and per-tab error indicators.
- Draft and autosave where data loss would hurt (product editor, assisted order, CMS).

### 6.5 Confirmations and destructive actions
- **Light:** undo toast (archive, remove item).
- **Standard:** confirmation dialog stating the effect and what will be notified ("Cancel order CC-2026-000123? The customer will be refunded ₦12,000 as store credit.").
- **High risk:** typed confirmation (suspend tenant, reopen a closed period, delete account), reason field where the action is audited (cancel, refund, reassign branch, impersonate).

### 6.6 Notifications inside the product
- **Toasts** for results of actions; **banners** for persistent conditions; **notification centre** (bell) for events relevant to the user; **badges** on menu items (pending payments, requests).
- Real-time updates (new web order, status changes) appear without reload with a subtle highlight; avoid layout jumps (show "3 new orders, refresh" on tables the user is reading).

### 6.7 Permissions UX
- Menus, tabs and buttons reflect the user's permissions; users never see screens they cannot use.
- When an action is unavailable because of the record's state, explain the reason and the alternative ("Production has started. Request cancellation instead").

### 6.8 Dates, time and numbers
- All times in the tenant's time zone, with relative time for recent events ("12 min ago") and exact time on hover.
- Order due times use "Today 2:30 PM", "Tomorrow 10:00 AM" and highlight overdue in the danger colour.
- Percentages and amounts always show units; negative amounts (refunds) are signed and use text plus colour.

### 6.9 Responsive expectations by surface
| Surface | Phone | Tablet | Desktop |
|---|---|---|---|
| Storefront, auth, customer dashboard | Primary design target | Adapts | Adapts, richer layout |
| Rider view | Only target | n/a | n/a |
| Production staff, Collection | Works | Primary target | Works |
| Customer Service, Finance, Marketing, Owner, Store Keeper, Platform console | Read and light actions | Works | Primary target |
| Branch Manager, Logistics | Works | Primary target | Primary target |

### 6.10 Performance feel
- Storefront pages should feel instant: skeletons, optimistic UI for cart actions, image lazy loading with blur-up, and no layout shift. Back-office tables should show data within about 1 to 2 seconds.

---

## 7. Status models and visual semantics

Use one status chip component everywhere: **icon + label + colour**, with the same colour meaning on every surface. Semantic families: neutral (not started), info (in progress), attention (needs someone's action), success (good end state), warning (at risk or waiting), danger (failed or cancelled).

### 7.1 Order status
| Internal status | Customer sees | Staff sees | Family |
|---|---|---|---|
| Draft | Awaiting payment | Draft | neutral |
| PendingPayment | Awaiting payment | Pending payment | warning |
| PaymentReview | Payment under review | Payment review (bank transfer) | attention |
| Confirmed | Order confirmed | Confirmed | info |
| InProduction | Being prepared | In production | info |
| QualityCheck | Final checks | Quality check | attention |
| ReadyForCollection | Ready for pickup (pickup orders) or Ready for dispatch (delivery orders) | Ready for collection | success (light) |
| OutForDelivery | On the way | Out for delivery | info |
| Delivered / Collected | Delivered or Collected, awaiting your confirmation | Delivered / Collected | success (light) |
| Completed | Completed | Completed | success |
| Cancelled | Cancelled | Cancelled | danger |
| Refunded | Refunded | Refunded | neutral |
Extra flags (secondary badges): **Cancellation requested**, **Change requested**, **Issue open**, **Urgent**, **Late** (past due), **Balance due**, **Edited**.

### 7.2 Other status models
| Model | States | Notes |
|---|---|---|
| Payment | Unpaid, Part paid, Paid, Refunded, Part refunded | Shown next to order status; deposit and balance due must be visible |
| Payment attempt / transaction | Pending, Under review, Successful, Failed, Refunded | Bank transfers show "Under review" until confirmed |
| Production ticket | Queued, Baking, Cooling, Decorating, Ready, On hold, Remake | Urgent flag; due time |
| Collection check | Waiting, Passed, Failed (with reason) | Failed returns cake to production |
| Delivery | Awaiting rider, Assigned, Out for delivery, Delivered, Failed (reason), Rescheduled | Proof of delivery attached |
| Refund | Requested, Approved, Rejected, Processing, Paid, Failed | Destination: original method or store credit |
| Cancellation or change request | Pending, Approved, Rejected | SLA timer for staff |
| Issue report / complaint | Open, In progress, Resolved | Linked to order |
| Review | Pending, Approved, Rejected | Staff reply optional |
| Expense | Pending, Approved, Rejected | |
| Cash-up | Open, Closed, Needs approval, Approved | Variance shown |
| Financial period | Open, Locked | |
| Purchase order | Draft, Sent, Part received, Received, Cancelled | |
| Stock transfer | Draft, In transit, Received, Cancelled | Sender and receiver confirmation |
| Tenant | Active, Suspended, Pending setup | |
| Domain | Unverified, Verified, SSL pending, SSL active | |
| User (staff) | Invited, Active, Suspended | |
| Customer membership | Active, Left, Blocked | |

### 7.3 Customer actions by order state
The server decides which actions are available; design the buttons and the messages for each case. Primary action is in **bold**.

| Order state | Actions the customer may see |
|---|---|
| Awaiting payment | **Pay now**, Cancel (instant, no fee), Request change, Track |
| Payment under review | Upload or replace proof, Cancel, Track |
| Confirmed, before cut-off and production | **Track**, Pay balance (if deposit), Cancel (with refund quote and any fee), Request change |
| Confirmed, inside cut-off window | Track, Pay balance, **Request cancellation** (staff approve), Contact support |
| In production or Final checks | Track, Pay balance, Request cancellation, Contact support |
| Ready for pickup | **Pay balance** (if due) with pickup code or QR, Contact support, Report a problem |
| On the way | **Track rider** (name, phone, ETA), Contact support |
| Delivered or Collected | **Confirm receipt and close**, **Report a problem**, Download invoice, Reorder |
| Completed | **Leave a review**, Reorder, Download invoice, Report a problem |
| Cancelled or Refunded | View refund status, Download credit note or invoice, **Reorder** |
Cancellation is never offered from "Ready for pickup" onward. Show the refund quote (refund, fee, destination) before any cancel confirmation. **[Decision]** whether "Request change" remains available after production starts (current rule: before production only).

---

## 8. Surface 1: Platform console (master tenant)

**Users:** Super Admin (full), Platform Support (read-mostly). **Priority:** minimal console P0 (login, dashboard, tenants, domains); the rest P2 (shown as "Coming soon" until built). **Look:** platform brand, desktop first, dense and calm.

| ID | Screen | Purpose and content | Key actions | Notes |
|---|---|---|---|---|
| PL-01 | **Super Admin login** (the master host's landing page) | Only a login: platform logo, email, password, "Forgot password", optional 2FA step. No shop, no marketing. | Sign in, reset password, enter 2FA code | Tenant staff cannot sign in here: show "This sign-in is for platform administrators. Staff sign in at your shop's address." |
| PL-02 | **Dashboard** | KPI tiles: tenants (active, suspended, pending), new tenants this month, platform-wide order count and sales aggregates (no tenant-private detail), failed jobs, API health. Lists: recent tenants, recent audit events, alerts. | Jump to tenant, create tenant | Aggregates only. |
| PL-03 | **Tenants list** | Table: name, slug, primary domain, status, plan, branches count, created date, last activity. Filters: status, plan, search. | Create, open, suspend or reactivate (row menu) | Bulk actions not needed. |
| PL-04 | **Create tenant wizard** | Steps: 1 Business basics (name, slug, country, time zone, currency); 2 Owner (name, email, phone; invitation or temporary password in development); 3 Domain (enter domain or sub-domain, shows DNS instructions, verification status); 4 Branding (optional logo, colours with live preview); 5 Defaults (tax, order rules, plan, feature flags); 6 Review and create. Success page: summary, owner invite status, links to the new storefront and admin. | Back, next, save draft, create | Validate slug and domain uniqueness live. |
| PL-05 | **Tenant detail** | Header: name, status chip, primary domain, links (storefront, admin). Tabs: **Overview** (key facts, counts), **Domains** (list, add, verify, set primary, SSL status), **Plan and flags** (plan, feature toggles), **Owner and users** (owner, resend invite, reset access), **Usage** (orders, storage, messages), **Activity** (audit events), **Danger zone** (suspend, reactivate, delete [Decision]). | Edit, suspend (typed confirmation), impersonate (reason and duration), resend invite | Suspension message preview. |
| PL-06 | **Domains** | All domains across tenants with owner tenant, status, verification method, SSL. | Add, verify, remove | Duplicate host errors explained. |
| PL-07 | **Plans** | Plan list and editor: name, price, limits (branches, staff, products), included features. | Create, edit, retire | P2, optional. |
| PL-08 | **Feature flags** | Matrix of features by tenant (inventory, SMS, WhatsApp, store credit, guest checkout, blog, reports) with defaults per plan. | Toggle per tenant, bulk apply | Changes take effect immediately; show impact note. |
| PL-09 | **Platform users** | Super Admins and Support: name, role, status, last sign-in. | Invite, change role, suspend, reset 2FA | |
| PL-10 | **Impersonation** | Start dialog (choose tenant and user, reason required, duration 15 to 60 min); active and past sessions list. Active session shows the persistent banner (see 2.3). | Start, extend, end | Everything audited. |
| PL-11 | **Audit logs** | Filterable table: time, actor, tenant, action, entity, before/after diff drawer, IP. | Filter, export | Immutable; read only. |
| PL-12 | **System health** | Status cards: database, API, background jobs, queues, storage, email provider, payment gateways, last backup; recent errors. | Open job dashboard, refresh | |
| PL-13 | **Platform settings** | Branding of the console, email sender, default templates, legal links, security settings (password policy, 2FA required). | Edit, save | |
| PL-14 | **My account** | Profile, change password, 2FA setup, active sessions. | Edit, sign out everywhere | |

**Console-specific states:** a tenant being created shows a progress state (provisioning roles and settings); a suspended tenant is visibly muted everywhere in lists.

---

## 9. Surface 2: Customer hub ("My Cake Shops", master host)

**Users:** customers with an account at one or more tenants. **Priority:** P0 (needed to prove multi-tenant customers), polish P1. **Look:** platform brand, friendly, mobile first.

| ID | Screen | Purpose and content | Key actions |
|---|---|---|---|
| HB-01 | **Hub sign in** | Email or phone with password or one-time code; link to create an account (explain: "One login for every cake shop on [Platform]"). | Sign in, OTP, forgot password |
| HB-02 | **My Cake Shops** | A card per business the customer has joined: logo, name, last order date, active orders badge, "Open shop" and "Open my orders". Empty state explains how to join (visit a shop and sign in). | **Open** (single sign-on to that tenant), search shops |
| HB-03 | **Account settings** | Identity shared across all shops: name, email, phone (with verification), password, 2FA, connected sign-ins, delete account. A clear banner: "These details apply to every cake shop you use." | Edit, verify, delete account (typed confirmation; explains that data at each shop is anonymised) |
| HB-04 | **Redirecting** | Short transition screen shown during single sign-on ("Taking you to XYZ…") with fallback link. | none |

---

## 10. Surface 3: Customer authentication (tenant host)

All tenant-branded; also available inline in checkout. **Priority:** P0.

| ID | Screen | Content and rules |
|---|---|---|
| AU-01 | **Sign in** | Tabs or toggle: email or phone, password or "Send me a code". Social sign-in (Google) optional [Decision]. Generic error messages (never reveal if an account exists). Link to register and forgot password. |
| AU-02 | **Create account** | Name, email, phone, password (strength meter) or code. Terms and privacy acceptance, marketing opt-in (unchecked). If the email already has an account on the platform: friendly "You already have an account. Sign in to join [Business]." |
| AU-03 | **OTP entry** | Six boxes, resend timer, change number link, attempts remaining message. |
| AU-04 | **Join [Business]** | Shown when an existing platform account signs in on this tenant for the first time: "Welcome to [Business]. Join with your existing account." Terms, marketing opt-in, confirm. Shows which details are shared (name, email, phone). |
| AU-05 | **Verify email or phone** | Prompts with code entry; non-blocking where possible. |
| AU-06 | **Forgot and reset password** | Request, "check your email" confirmation, reset form with strength meter, success. |
| AU-07 | **Session expired** | Modal or page: "Please sign in again. We kept your cart." with return to the same place. |
| AU-08 | **Inline checkout gate** | See ST-14. |
| AU-09 | **Staff sign in** (`/admin/login`) | Tenant logo, email, password, 2FA step for Owner and Finance, forgot password, "This is for staff. Shopping? Go to the shop." |
| AU-10 | **Accept staff invitation** | Set name, password, 2FA setup if required; lands on the role's dashboard. |

---

## 11. Surface 4: Tenant storefront (public)

**Users:** visitors and customers. **Priority:** P0. **Look:** fully themed. **Goal:** a modern, appetising, mobile-first cake shop. The landing page of each tenant (for example `xyz.localhost`, `abc.localhost`) is this storefront, listing that tenant's categories and all its products.

### 11.1 Global storefront elements
- **Header:** logo; category navigation (mega menu with category images on desktop, drawer on mobile); search with suggestions (products and categories); **"Ordering from" indicator** showing the chosen fulfilment and branch ("Pickup · Lekki branch" or "Delivery to Ikeja"), tappable to change; account menu (Sign in / name); cart with item count and mini-cart drawer.
- **Announcement bar** (optional): promotions, delivery cut-off ("Order before 4 PM for next-day").
- **Footer:** about, branches (names, addresses, hours, phones), contact, social links, policy links (delivery, cancellation, privacy, terms), payment method icons, newsletter (optional), optional "Powered by" link [Decision].
- **Location and fulfilment prompt [Decision]:** either ask once on first visit ("How would you like to get your order? Pickup or Delivery, and where?") and remember, or ask on the product page only. The product page and cart must always allow changing it.

### 11.2 Screens
| ID | Screen | Content | Key behaviours |
|---|---|---|---|
| ST-01 | **Home** | Hero banners (carousel, tenant-managed), featured categories grid, best sellers, current promotions, brand sections if the tenant has sub-brands (for example "Cakes", "Appetizers", "Ice cream"), delivery and pickup information with branches, testimonials, optional blog highlights, footer. Must list products so a visitor can start shopping immediately. | Tap a category or product; shop-by-occasion shortcuts are optional |
| ST-02 | **Shop (all products)** | Product grid for all of the tenant's products with filter and sort, result count, pagination or infinite scroll. | See 11.3 |
| ST-03 | **Category listing** | Category banner and description, breadcrumb, sub-category chips, same grid and filters. | Multi-category filter; see 11.3 |
| ST-04 | **Search results** | Query, filters, "did you mean", empty state with suggestions and popular categories. | |
| ST-05 | **Product details** | See 11.4 (the most important screen). | |
| ST-06 | **Mini-cart drawer** | Items with option summary, quantity, remove, subtotal, "View cart" and "Checkout". | |
| ST-07 | **Cart** | See 11.5. | |
| ST-08 | **Checkout** | See 11.6 (including the sign-in gate ST-14). | |
| ST-09 | **Order placed (success)** | Order number, status, summary, fulfilment (branch, date, slot, address), what happens next (steps), payment instructions if bank transfer, buttons: **View in my dashboard**, Continue shopping, Add to calendar, Share. | |
| ST-10 | **Payment failed** | Reason, safe message ("You have not been charged" or "Check with your bank"), **Try again**, Choose another method, Contact us. Order is kept unpaid. | |
| ST-11 | **Awaiting bank transfer confirmation** | Transfer details with copy buttons, amount, reference, upload proof, "We'll notify you when confirmed", link to dashboard. | |
| ST-12 | **Track order (public)** | Order number plus phone or email form; result shows status timeline only (no address or payment details). Offer sign in for full detail. | |
| ST-13 | **CMS pages, FAQ, contact, blog** | About, delivery policy, cancellation policy, privacy, terms, FAQ (accordion with search), contact (branches, map links, phones, form), blog list and post. | |
| ST-14 | **Sign-in gate (inline at checkout)** | See 11.6. | |
| ST-15 | **Branch and fulfilment selector (modal or panel)** | Pickup versus Delivery, branch list (cards), delivery address entry with fee and eligible branches. Reused on product page, cart and header. | |
| ST-16 | **Suspended or unavailable shop** | See section 15. | |

### 11.3 Listing, filtering and search rules
- Filters: **multi-select categories**, **price range** (slider with min and max inputs), optional brand, availability at the chosen branch, sort (recommended, newest, price low to high, price high to low, popularity). Filter state is in the URL.
- Desktop: left filter sidebar. Mobile: "Filter and sort" button opening a full-height sheet with an "Apply (24 results)" button and "Clear all".
- Product card: image (hover or swipe to second image), name, short descriptor, price ("From ₦8,500"), category tag, badges (New, Best seller, Limited), quick add or "Choose options" (products with required options always open the product page), wishlist optional [Decision].
- Show only products that are active and available at the selected branch; when no branch is chosen show all and indicate "Available at 2 of 3 branches" where useful.
- Empty results: clear filters, suggest categories, show best sellers.
- Pagination or infinite scroll must preserve scroll position when returning from a product page.

### 11.4 Product details page (ST-05): detailed requirements
**Layout (desktop):** gallery left, purchase panel right, details below. **Mobile:** gallery, title and price, options, then a sticky bottom bar with price and "Add to cart".

1. **Gallery:** main image with zoom, thumbnails, swipe on mobile; the image **switches when a colour or variety with an image is chosen**.
2. **Title, short description, rating summary (stars and count), price.** The price shows "From ₦X" until required options are chosen, then updates **live** to the exact price (include a subtle price-change animation).
3. **Option groups**, each with a clear label, required marker and selected value:
   - **Variety** (for example flavour or type): chips or dropdown.
   - **Colour:** **swatches** (hex colour or image) with the colour name on select; optional "custom colour" note if the product allows it.
   - **Size:** chips with serves-count hint ("8 inch, serves 10 to 12") and price difference ("+₦4,000").
   - **Custom groups** (filling, layers, box quantity): chips, dropdown or multi-select as configured.
   - Options not available at the chosen branch are visibly disabled with a reason.
4. **Add-ons:** checkbox cards with image, name and price (candles, balloons, card).
5. **Personalisation:** message on cake (character counter, limit, preview style [Decision]), **reference image upload** (drag and drop, progress, remove), design notes textarea.
6. **Fulfilment:** toggle **Pickup** or **Delivery by rider**.
   - Pickup: **branch picker** cards (name, address, opening hours, phone, map link, "Earliest: Tue 4 Nov").
   - Delivery: address entry (with area autocomplete), delivery **fee and zone** message, and **eligible branches** (default pre-selected; the customer can choose which branch the order goes to).
   - Only branches that offer the fulfilment type, serve the zone and can make every item are listed; the rest are hidden or shown disabled with a reason.
7. **Date and time slot:** calendar with disabled dates explained on tap ("Fully booked", "Closed (public holiday)", "Needs 48 hours' notice"), the earliest available date highlighted, then a list of time slots with remaining availability.
8. **Quantity stepper, price summary (item, add-ons, delivery estimate), Add to cart.** Disabled until all required choices are valid; the button explains what is missing ("Choose a size").
9. **Details accordions:** description, ingredients and allergens, care and storage, delivery and pickup information, cancellation policy.
10. **Reviews:** rating distribution, list with photos, sort and filter, "Write a review" for verified buyers.
11. **Related products** and "Customers also bought".
**States to design:** loading skeleton; product unavailable at the chosen branch (offer other branches); no slots available in the next N days; price changed after switching branch (notice); required option missing; image upload error; out of stock or archived product (410-style page with alternatives).

### 11.5 Cart (ST-07)
- Line items: image, name, **full option summary** (variety, colour, size, add-ons), message on cake, reference image thumbnail, quantity, line price, edit and remove.
- **Fulfilment and branch panel** (editable): "PICKUP at [branch]" or "DELIVERY to [address] from [branch]", date and slot, with a validity indicator.
- **Notices area:** price changed, slot no longer available, branch conflict, item unavailable.
- Coupon field (applied state, error state, remove).
- **Price breakdown:** subtotal, add-ons, discount, delivery fee, tax (VAT, included or added per tenant), **total**, and **amount due now** if a deposit applies (with balance due later).
- Rules: one branch and one fulfilment type per cart; changing them re-validates and shows what changed.
- Empty cart: illustration, "Start shopping", best sellers.
- Merge conflict (after sign-in): "You have items from an earlier visit for a different branch. Which would you like to keep?" with both summaries.

### 11.6 Checkout (ST-08) and the sign-in gate (ST-14)
**Steps (stepper on desktop, progress bar on mobile):** 1 Sign in or create account, 2 Details, 3 Payment, 4 Review and place order.
1. **Sign-in gate:** shown to visitors when they press Checkout. Two columns on desktop (Sign in / Create account) with the **order summary visible beside it** so nothing feels lost; on mobile tabs above a collapsed summary. Includes OTP option, optional Google sign-in, and "Continue as guest" only when the tenant enables guest checkout. After success: cart merge, re-validation notices, and return to the same step. If an existing platform account is found, show the "Join [Business]" confirmation inline.
2. **Details:** recipient name and phone (default from profile, "ordering for someone else" toggle), delivery address (saved addresses list, add new), delivery instructions, gift message, order notes, contact preferences.
3. **Payment:** methods as cards: **Card** (gateway popup or redirect), **Bank transfer** (instructions shown after placing; proof upload), **Store credit** toggle (balance shown) when enabled; **Pay in full or pay deposit** choice where a deposit is required (show amounts today and balance later and when it is due).
4. **Review and place order:** everything editable via "Edit" links, policies acknowledgement, **Place order** with total.
- Pending states: payment processing (do not double submit), redirect returning states, timeout handling.
- Errors: payment declined, gateway unavailable, slot taken meanwhile (offer next available), price changed (confirm new total).
- **Slot hold:** while the customer pays, their date and slot are held for a short, tenant-set time (for example 15 minutes). Show a subtle countdown ("Your slot is held for 14:20"), warn at one minute, and on expiry offer the next available slots without losing the cart.
- Persistent mini summary (sticky on desktop, collapsible on mobile).
- Trust elements: secure payment note, cancellation policy summary, support contact.

### 11.7 Storefront content that the Marketing role controls (design the blocks)
Hero banner (image, headline, subtext, button, position), announcement bar, featured categories, featured products, promo tiles, testimonial, FAQ, static page templates (text, image and text, columns), blog post template, footer columns, SEO metadata fields (title, description, share image).

---

## 12. Surface 5: Customer dashboard (`/account`, tenant host)

**Users:** signed-in customers. **Priority:** P0 (orders, tracking, cancel, close, payments, transactions), P1 polish. **Look:** tenant-branded, mobile first. A customer sees **only this business's data**. A header link "My Cake Shops" appears when the customer belongs to more than one business.

### 12.1 Navigation
Desktop: top bar with logo, Shop, Orders, Transactions, Account menu, cart. Sidebar inside `/account`. Mobile: bottom tabs (Home, Orders, Transactions, Account) and "More" (addresses, special dates, reviews, support, notifications, profile, privacy, My Cake Shops).

### 12.2 Screens
| ID | Screen | Content | Key actions |
|---|---|---|---|
| CD-01 | **Overview** | Greeting. Summary cards: Active orders, Next pickup or delivery (date, time, place), Outstanding balance, Store credit (if enabled). **Active orders** list with status chips and a progress indicator. Quick actions: **Place new order**, Track an order, Reorder last order, View transactions. Recent transactions (3). Upcoming special dates ("Mum's birthday in 5 days: order a cake"). | Open order, pay balance, quick actions |
| CD-02 | **My orders** | Tabs: **Active, Completed, Cancelled, All**. Search by order number. Filters: status, date range, fulfilment type. Row: order number, placed date, first item image and "+2 more", **"PICKUP at [branch]" or "DELIVERY from [branch]"**, requested date and time, customer-facing status chip, payment chip (Paid, Balance ₦X due), total, primary action. | Open, pay, track, reorder |
| CD-03 | **Order detail** | See 12.3. | |
| CD-04 | **Cancellation dialog** | Shows the **cancellation quote**: refund amount, fee (if any), where the money goes (original method or store credit), policy summary, reason (required), confirm. Variant for "Request cancellation" (staff will review; shows expected response time). | Confirm, keep order |
| CD-05 | **Request change dialog** | What to change (date or slot, message, address, other), details, submit; explains staff will confirm. | Submit |
| CD-06 | **Confirm receipt and close** | Prompt: "Did everything arrive as expected?" with **Yes, close order** or **Report a problem**; after closing, ask for a review. | Close, report |
| CD-07 | **Report a problem** | Type (wrong cake, damaged, late, other), description, photos, preferred resolution; submit; shows confirmation and the new ticket. | Submit |
| CD-08 | **Pay balance or retry payment** | Amount due, methods (card, bank transfer, store credit), proof upload for transfer, result screens. | Pay, upload proof |
| CD-09 | **Transactions** | One history of **payments, refunds and store credit entries**. Summary strip: total paid, refunded, outstanding. Filters: type, status, date range, order. Columns: date, reference, linked order, method, amount (credits and debits signed), status. Pending bank transfers show "Upload proof" and a verification status. Detail drawer: all details, **download receipt**, link to order. | Filter, open, download, upload proof |
| CD-10 | **Store credit (wallet)** | Balance, history (refund credits, goodwill credits, top-ups, spending), top-up if the tenant allows. Rule: credit works only with this business. | Top up, view |
| CD-11 | **Addresses** | List, add and edit (state, area, street, landmark, phone), default address, delete. | CRUD |
| CD-12 | **Special dates** | Birthdays and anniversaries with who it is for, date, reminder lead time; reminders via email or other channels. | CRUD |
| CD-13 | **My reviews** | Reviews written, status (pending, approved), staff replies; list of completed orders awaiting a review. | Write, edit |
| CD-14 | **Support** | Tickets list and conversation thread (linked to an order), new ticket with order picker, attachments. | Create, reply |
| CD-15 | **Notifications** | In-app notification list and **preferences** (channels per event type: email, SMS, WhatsApp where enabled; marketing opt-in). | Mark read, edit preferences |
| CD-16 | **Profile and security** | Name, email, phone (verification states), password change, 2FA (optional), active sessions. Notice: "Name, email, phone and password apply to every cake shop you use." | Edit, verify, change password |
| CD-17 | **Privacy** | Export my data (for this business), **Leave this business** (explains consequences; other businesses unaffected), consent management. | Export, leave (typed confirmation) |

### 12.3 Order detail (CD-03) content
1. **Header:** order number (copy), placed date, **status chip**, payment chip, flags, and the **primary action** from section 7.3.
2. **Status timeline** (placed, paid, confirmed, being prepared, ready, on the way, delivered, completed) with timestamps and short descriptions; updates live; shows rider name, phone and ETA when out for delivery.
3. **Items:** each with image, name, **chosen variety, colour and size**, add-ons, **message on cake**, reference image, design notes, quantity, price.
4. **Fulfilment panel:** for pickup, branch name, address, hours, phone, map link, **pickup code and QR**, pickup window; for delivery, address, dispatching branch, delivery fee, instructions, rider details when assigned; requested date and slot.
5. **Payment panel:** totals (subtotal, discount, delivery, tax, total), deposit paid, **balance due and Pay balance**, attempt list with statuses, bank transfer instructions and proof upload, refunds.
6. **Documents:** invoice, receipts, credit note.
7. **Actions** (only those allowed): Track, Cancel or Request cancellation, Request change, Confirm receipt and close, Report a problem, Reorder, Leave a review, Contact support.
8. **Conversation:** notes and updates from staff visible to the customer, plus the linked support thread.
9. **Help:** branch phone and WhatsApp (if configured), cancellation policy link.

---

## 13. Surface 6: Staff back-office (`/admin`, tenant host)

### 13.1 Shell
- **Left navigation** (collapsible; icons and labels) with module groups; **top bar**: tenant logo and name, **branch switcher**, global search (order number, customer phone or name), **notifications bell**, help, user menu (profile, security, sign out). Role-specific menu (13.2).
- **Page header pattern:** title, breadcrumb, status chips, primary action on the right, tabs below.
- **Tablet and phone variants** for production staff, collection, riders and logistics (large touch targets, simplified navigation).
- **Real-time:** new web orders and status changes appear with a subtle highlight.

### 13.2 Role-based navigation matrix (✔ visible, V view only, O own or assigned only, — hidden)
| Module | Owner | Finance | Branch Mgr | Cust. Service | Prod. Mgr | Prod. Staff | Collection | Logistics | Rider | Store Keeper | Marketing |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Dashboard (role-specific) | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Orders | ✔ | V | ✔ | ✔ | V | O (tickets) | ✔ (review and sign-out) | V | O | — | — |
| Assisted order entry | ✔ | — | ✔ | ✔ | — | — | — | — | — | — | — |
| Payments inbox | ✔ | ✔ | V | ✔ (confirm, record) | — | — | — | — | — | — | — |
| Requests (cancellation, change, issues) | ✔ | V | ✔ | ✔ | — | — | — | — | — | — | — |
| Production | ✔ | — | ✔ | V | ✔ | O | V | V | — | V | — |
| Collection | ✔ | — | ✔ | V | V | — | ✔ | V | — | — | — |
| Logistics and delivery | ✔ | — | ✔ | V | — | — | V | ✔ | O | — | — |
| Catalog | ✔ | V | ✔ (availability and price override) | V | V | V | V | V | — | V | ✔ |
| Inventory | ✔ | V | ✔ | — | V | — | — | — | — | ✔ | — |
| Finance (refunds, expenses, cash-up, ledger, reconciliation, tax, periods) | ✔ | ✔ | V (own branch) | — | — | — | — | — | — | — | — |
| Customers | ✔ | V | ✔ | ✔ | — | — | — | V | — | — | V (marketing lists) |
| Marketing and CMS | ✔ | — | — | — | — | — | — | — | — | — | ✔ |
| Reviews and care | ✔ | — | ✔ | ✔ | — | — | — | — | — | — | ✔ (reviews) |
| Reports | ✔ | ✔ | Branch | Limited | Production | — | — | Delivery | — | Stock | Marketing |
| Settings and branding | ✔ | — | V (own branch) | — | — | — | — | — | — | — | V |
| Staff and roles | ✔ | — | ✔ (own branch staff) | — | — | — | — | — | — | — | — |
| Audit log | ✔ | V | — | — | — | — | — | — | — | — | — |
Owners can edit permissions and create custom roles, so the navigation must be generated from permissions, not hard-coded per role.

### 13.3 Role-specific dashboards (DB-xx)
| ID | Role | Widgets (top to bottom, left to right) |
|---|---|---|
| DB-01 | **Owner** | Today's sales vs yesterday, orders by status (funnel), late orders, branch comparison (sales, orders, on-time rate), top products, pending approvals (refunds, expenses, requests), revenue vs expenses trend, alerts |
| DB-02 | **Finance** | Payments to confirm (count, oldest), pending refunds and expenses, cash-up variances, outstanding balances ageing, revenue vs expenses, period status |
| DB-03 | **Branch Manager** | Today's orders by status for the branch, capacity used vs available today and next 7 days, late and at-risk orders, staff on duty, stock alerts, branch sales |
| DB-04 | **Customer Service** | New web orders (live), payments awaiting confirmation, cancellation and change requests, open issues and tickets, unpaid orders about to expire, quick "New assisted order" |
| DB-05 | **Production Manager** | Today's bake sheet summary, tickets by status and assignee, capacity vs booked, urgent and on-hold tickets, remakes |
| DB-06 | **Production Staff (Baker, Decorator)** | "My tickets" sorted by due time with big status buttons; urgent first; nothing else |
| DB-07 | **Collection Officer** | Queue of cakes ready for checking by due time, failed checks today, pickups waiting for release |
| DB-08 | **Logistics Officer** | Cakes signed out and not yet assigned, today's deliveries by status and rider, pickups expected, failed deliveries |
| DB-09 | **Dispatch Rider** | My deliveries today (cards with time, address, status); one primary action per card |
| DB-10 | **Store Keeper** | Low-stock alerts, purchase orders awaiting receipt, transfers in transit, wastage this week, stock count schedule |
| DB-11 | **Marketing** | Active promotions and coupon usage, content to review (reviews pending), traffic or sales uplift, scheduled banners |

### 13.4 Orders module (OR-xx) (P0)
| ID | Screen | Content | Key actions and rules |
|---|---|---|---|
| OR-01 | **Orders list** (table and kanban toggle) | Filters: branch, status, date (requested and placed), channel (Web, Phone, WhatsApp, Instagram, Walk-in), fulfilment type, payment status, assignee, search by number, phone or name. Saved views ("Today's pickups", "Late"). Table columns: number, customer, branch, fulfilment, requested date and slot, status, payment, total, flags. Kanban columns follow statuses; cards show key cake details. | Open, bulk print slips, export; new orders highlighted live |
| OR-02 | **Order detail** | Header: number, status, flags, primary action by role. Sections: **timeline** (every transition with who and when), **items** (full option snapshot, message, design notes, reference images, allergens), **customer** card (contact, history, notes), **fulfilment** (pickup or delivery, branch, address, slot), **payments** (totals, deposit, balance, attempts, proofs, refunds), **production tickets** progress, **collection** record, **delivery** record, **notes** (internal and customer-visible), **attachments**, **audit trail**. | Edit order (before production), reassign branch (reason, before production), cancel (reason, refund quote), record payment, print slip and invoice, add note, message customer |
| OR-03 | **Assisted order entry** | Fast form for phone, WhatsApp, Instagram and walk-in: customer lookup or create (name, phone; account optional), channel selector, product picker with the same option logic as the storefront, fulfilment and branch, date and slot with capacity, price summary, discounts, payment (record cash, POS, transfer, or send a payment link), notes. Side panel shows live order summary. | Save as draft, place order; keyboard-friendly; recent customers; duplicate last order |
| OR-04 | **Payments inbox** | Queue of bank transfers awaiting confirmation with proof image viewer, amount, reference, order summary, age. | Confirm, reject (reason), flag to Finance |
| OR-05 | **Requests queue** | Tabs: Cancellation requests, Change requests, Issue reports. Each item: order, customer, reason, refund quote, SLA timer, order state. | Approve, reject (with note), open order; decision notifies the customer |
| OR-06 | **Edit order dialog or page** | Editable fields only while allowed (date and slot, message, address, items); shows what is locked and why; notifies the customer. | Save changes |
| OR-07 | **Reassign branch dialog** | Eligible branches with capacity and availability; reason; confirms both branches and the customer are notified. | Confirm |
| OR-08 | **Cancel order dialog** | Reason, refund quote and policy, who is notified, refund destination. | Confirm |

### 13.5 Production module (PR-xx) (P0)
| ID | Screen | Content | Key actions |
|---|---|---|---|
| PR-01 | **Production board** (branch and date) | Columns Queued, Baking, Cooling, Decorating, Ready, with On hold and Remake lanes. Ticket card: order number, product, **size, variety, colour**, message, due time, assignee, urgent flag, allergens icon. | Drag or tap to change status, assign, flag urgent, open ticket |
| PR-02 | **Ticket detail** (drawer) | Full cake details: options, message on cake, design notes, **reference images** (zoom), allergens, customer note, due time, history. | Advance status, hold, remake (reason), report issue |
| PR-03 | **Daily bake sheet** | Aggregated by product, size and variety for a branch and date; totals per item; per-ticket list below; printable. | Print, export, filter by branch and date |
| PR-04 | **Capacity view** | Calendar heatmap of booked vs available production units per day; day detail shows orders and slots. | Adjust capacity, block date |
| PR-05 | **My tickets** (tablet and phone for staff) | Only my assigned tickets, large cards sorted by due time, one big button for the next status, details in an expandable area. | Advance status, report issue |

### 13.6 Collection module (CL-xx) (P0)
| ID | Screen | Content | Key actions |
|---|---|---|---|
| CL-01 | **Collection queue** | Orders whose cakes are all ready, sorted by due time; shows fulfilment type, customer, branch, balance due. | Open check |
| CL-02 | **Check screen** | **Checklist generated from the order** (size, variety, colour, message text, add-ons, allergens, design, payment balance), each as a tick row with the expected value shown large beside the field to compare to the physical cake; reference image; notes. | Tick items, **Pass and sign out** (disabled until all ticked), **Fail** (reason; returns tickets to production) |
| CL-03 | **Order slip preview and print** | Print layout (A5 and thermal), print log. | Print, reprint (logged) |
| CL-04 | **Pickup release** | Enter or scan order number or pickup code, shows order, balance due, identity check prompt. | Release to customer (blocks if balance due) |
| CL-05 | **Collection history** | Past checks with result and who signed out; failure reasons. | Filter, open |

### 13.7 Logistics module (LG-xx) (P0)
| ID | Screen | Content | Key actions |
|---|---|---|---|
| LG-01 | **Logistics board** | Only orders already signed out. Tabs: Pickups, Deliveries. Deliveries grouped by zone and time slot with rider assignment; status chips; delivery fee; address summary. | Assign rider (single and batch), change status, open delivery |
| LG-02 | **Batch assign** | Select orders by zone and slot, choose rider, preview route order, confirm; rider capacity warnings. | Assign |
| LG-03 | **Delivery detail and status check** | Order summary, cake status, signed-out info, address and map link, customer phone, rider and ETA, proof of delivery. | Reassign, call, update status |
| LG-04 | **Failed deliveries and reschedule** | List with reason; reschedule dialog (date, slot, rider) and customer notification. | Reschedule, cancel |
| LG-05 | **Riders** | List with status, today's load, phone; add and edit rider. | CRUD |
| LG-06 | **Delivery reports** (see reports) | Success rate, times by rider and zone. | |

### 13.8 Rider mobile view (RD-xx) (P0, phone only)
| ID | Screen | Content |
|---|---|---|
| RD-01 | **My deliveries** | Today's list as large cards in route order: time, address summary, customer name, items count, status. One primary button per card ("Start delivery", "Arrived", "Mark delivered"). Pull to refresh; offline banner. |
| RD-02 | **Delivery detail** | Address with "Open in maps" and "Call customer" buttons, delivery notes, items summary (size, flavour, message), balance to collect (if any), order number. |
| RD-03 | **Out for delivery** | Confirmation that customer is notified, ETA. |
| RD-04 | **Proof of delivery** | Enter the customer's OTP **or** take a photo; recipient name; confirm. |
| RD-05 | **Failed delivery** | Reason list (not home, wrong address, refused, other), note, photo; returns to dispatch. |

### 13.9 Catalog module (CT-xx) (P0)
| ID | Screen | Content | Key actions and rules |
|---|---|---|---|
| CT-01 | **Categories** | Tree with drag-and-drop ordering, parent and child, active toggle, product count, image. | Add, edit, reorder, deactivate, delete (blocked when products exist unless reassigned: explain and offer reassign) |
| CT-02 | **Category editor** | Name, slug, parent, description, image, SEO fields, **products in this category** (bulk map and unmap). | Save |
| CT-03 | **Products list** | Table or grid toggle, filters (category, active, price, branch availability), bulk actions (activate, deactivate, map to category, duplicate), import and export. | Open, duplicate, bulk |
| CT-04 | **Product editor** (tabs with a persistent save bar) | **General** (name, slug, descriptions, SKU, lead time, production units, flags: active, featured; message on cake allowed and max length; reference image allowed; allergens), **Pricing and options** (base price; option groups), **Images** (multiple, reorder, set main, map an image to a colour or variety, alt text), **Categories** (**multi-select**), **Branch availability** (matrix with price overrides), **Add-ons**, **SEO**, **Preview** (storefront preview). | Save, publish toggle, preview as customer |
| CT-05 | **Option group editor** | Kind (Variety, Colour, Size, Custom), selection type (single or multiple), display style (chips, dropdown, swatch), required toggle, values list with drag order. Value editor: label, **colour hex or swatch image** (for colours), price delta or absolute price, production units, default, active, branch restrictions, image mapping. | Add, reorder, deactivate |
| CT-06 | **Add-ons** | Reusable add-ons with price, image, optional stock; attach to products. | CRUD |
| CT-07 | **Branch availability matrix** | Products (rows) by branches (columns) with availability toggles and price overrides. | Bulk edit |
| CT-08 | **Import and export** | CSV upload with validation preview, error list, download template. | Import |

### 13.10 Business setup and settings (BS-xx) (P0)
| ID | Screen | Content |
|---|---|---|
| BS-01 | **Business profile and branding** | Name, contact details, logo, favicon, colours, fonts, button style, **live storefront preview** with the contrast checker, social links, policies text, SEO defaults. |
| BS-02 | **Branches** | List and editor: name, code, address, map pin, phone, email, active, accepts pickup, accepts delivery, notes. Deactivation blocked with open orders (explain). |
| BS-03 | **Opening hours and holidays** | Weekly hours per branch; holiday and closure calendar with reasons. |
| BS-04 | **Capacity** | Default daily capacity per weekday and date overrides, calendar view. |
| BS-05 | **Delivery zones** | Zones list and editor (areas list or map), fee, free-delivery threshold, minimum order, branches serving each zone. |
| BS-06 | **Time slots** | Slot templates per branch with max orders per slot. |
| BS-07 | **Payments** | Enabled methods, gateway connection status, bank accounts for transfers (shown to customers), deposit rules (percentage, products, tenant default), balance due before collection. |
| BS-08 | **Order and customer rules** | Cut-off times (for example orders after 4 PM count for next day), lead-time defaults, **cancellation cut-off hours and refund policy** (full, fee percentage, deposit non-refundable, store credit only), auto-close hours, guest checkout toggle, store credit toggle, order number prefix, tax rate and inclusion. |
| BS-09 | **Notification templates** | Template list by event and channel; editor with placeholders, preview, test send. |
| BS-10 | **Domains** | Read-only list of the tenant's domains and status (managed by the platform). |

### 13.11 People (US-xx) (P0)
| ID | Screen | Content |
|---|---|---|
| US-01 | **Staff list** | Name, role(s), branch(es), status, last sign-in; filters. |
| US-02 | **Invite and edit staff** | Email, name, roles, branch assignments, access to all branches toggle (where allowed), suspend, resend invitation. Rule: you cannot grant permissions you do not hold. |
| US-03 | **Roles and permissions** | Role list (system and custom); **permission matrix editor** grouped by module with plain-language descriptions; duplicate role. |
| US-04 | **Customers list** | Name, phone, email, orders count, total spent, last order, tags, has account; search and filters. Only this tenant's customers. |
| US-05 | **Customer detail** | Profile, addresses, special dates, orders, transactions and store credit (with **issue goodwill credit** and reason), notes and tags (staff only), complaints. |

### 13.12 Finance module (FN-xx) (P0)
| ID | Screen | Content | Key actions |
|---|---|---|---|
| FN-01 | **Payments overview** | All payments with filters (method, status, branch, date), proof viewer, totals. | Confirm, reject, export |
| FN-02 | **Refunds** | Queue and detail: order, payment, amount, reason, requester, destination, approval status; rules by amount threshold. | Request, approve, reject, mark paid, retry |
| FN-03 | **Expenses** | List, entry form (branch, category, amount, date, vendor, receipt upload), approval queue. | Add, approve, reject |
| FN-04 | **Cash-up** | Daily per branch: expected cash (from payments and refunds), counted amount entry by denomination (optional), variance, notes, close, approval for large variances. | Close, approve |
| FN-05 | **Ledger** | Double-entry lines with filters (branch, account, date, source) and **drill-down** to the originating order, payment, refund or expense. Read-only. | Filter, drill down, export |
| FN-06 | **Reconciliation** | Import bank statement; two-column matching (statement lines vs payments) with suggested matches and confidence; matched, unmatched and manual match views. | Import, match, unmatch |
| FN-07 | **Tax summary** | Tax collected by period and branch. | Export |
| FN-08 | **Outstanding balances** | Orders with balance due, ageing buckets, customer contact actions. | Send reminder |
| FN-09 | **Period close** | Periods list with status; close, reopen (Owner only, typed confirmation and reason); explanation of what lock means. | Close, reopen |

### 13.13 Inventory module (IV-xx) (P1)
| ID | Screen | Content |
|---|---|---|
| IV-01 | **Ingredients** | Name, unit, reorder level, cost; low-stock flag. |
| IV-02 | **Stock by branch** | Quantity per ingredient per branch with movements drawer; alerts. |
| IV-03 | **Suppliers** | Contact details, items supplied. |
| IV-04 | **Purchase orders** | List, create (supplier, lines, expected date), send, **receive** (partial receiving, discrepancies). |
| IV-05 | **Stock transfers** | Between branches with sender and receiver confirmation flow and discrepancy handling. |
| IV-06 | **Wastage** | Record wastage with reason and photo. |
| IV-07 | **Stock counts** | Count sheet, variance, adjustment approval. |
| IV-08 | **Recipes** | Product or option value to ingredients per production unit; cost and margin display. |
| IV-09 | **Low-stock alerts** | Alert list with reorder suggestions. |

### 13.14 Marketing, reviews and customer care (MK-xx, CC-xx) (P1)
| ID | Screen | Content |
|---|---|---|
| MK-01 | **Coupons** | List, editor (type: percentage, fixed, free delivery; validity window; usage limits global and per customer; minimum order; scope by category, product or branch), performance. |
| MK-02 | **Banners** | Hero and announcement banners, scheduling, position, preview on desktop and mobile. |
| MK-03 | **Pages** | Static page editor (blocks, rich text), SEO, publish and schedule. |
| MK-04 | **FAQs** | Grouped questions, ordering. |
| MK-05 | **Blog** | Posts list and editor, categories, SEO. |
| MK-06 | **Menus and footer** | Header and footer link editor. |
| MK-07 | **Featured content** | Pick featured products and categories for the home page. |
| MK-08 | **Reviews moderation** | Queue with approve, reject, reply; filters. (Also used by Customer Service.) |
| MK-09 | **Campaign performance** | Coupon usage, sales uplift, top promotions. |
| CC-01 | **Complaints and tickets** | Queue with assignee, status, order link; filters; SLA. |
| CC-02 | **Ticket detail** | Conversation with the customer, internal notes, linked order and issue report, resolution actions (refund request, store credit, remake). |

### 13.15 Reports (RP-xx) (P0 for sales, orders, finance; P1 for the rest)
| ID | Report | Content |
|---|---|---|
| RP-01 | **Reports hub** | Cards by category with descriptions; recent and saved reports. |
| RP-02 | **Sales** | By day, week, month; by branch, category, product, channel, payment method; average order value; top products and customers. |
| RP-03 | **Orders** | Pipeline by status, lead-time adherence, cancellations and refunds, late orders. |
| RP-04 | **Production** | Throughput, remakes and reasons, capacity use. |
| RP-05 | **Collection and logistics** | Sign-out accuracy (failed checks), delivery success rate, rider performance, delivery times. |
| RP-06 | **Finance** | Revenue vs expenses, P&L summary, tax, outstanding balances, cash-up variance, refunds. |
| RP-07 | **Inventory** | Stock valuation, usage, wastage, reorder list. |
| RP-08 | **Customers** | New vs returning, retention, lifetime value. |
| RP-09 | **Saved and scheduled reports** | Name, filters, schedule, recipients, format. |
All reports share: date-range picker with presets, branch filter, comparison to previous period, chart plus table, drill-down to records, **export (CSV, Excel, PDF)**, print layout, and a restricted view by role (a branch manager only sees their branches).

### 13.16 Audit and account (AL-xx)
| ID | Screen | Content |
|---|---|---|
| AL-01 | **Audit log** | Filterable immutable list: time, user, action, entity, before and after diff, IP; export. |
| AL-02 | **My account** | Profile, password, 2FA, notification preferences, sessions. |
| AL-03 | **Notification centre** | Events for the user (new orders, requests, alerts) with read state and deep links. |

---

## 14. Messages and notifications (Surface 7)

All customer messages use the tenant's brand (logo, colours, sender name) and are editable by the tenant through templates with placeholders (`{customer_name}`, `{order_number}`, `{branch_name}`, `{requested_date}`, `{status}`, `{total}`, `{track_link}`). Design the **email layout** (header with logo, content card, primary button, order summary block, footer with contact and unsubscribe), a **short SMS and WhatsApp style** (plain text, link, under 300 characters), and **in-app notification** cards.

### 14.1 Customer messages
| Event | Channels | Key content | Priority |
|---|---|---|---|
| Welcome and joined business | Email | Greeting, how to order, link to account | P0 |
| Verification code (OTP) | SMS, Email | Code, expiry | P0 |
| Order placed | Email, in-app | Summary, fulfilment (branch, date, slot), payment status, track link | P0 |
| Payment received or failed | Email, in-app | Amount, reference, next step | P0 |
| Bank transfer proof received, confirmed or rejected | Email, in-app | Status, reason if rejected, action | P0 |
| Order confirmed | Email, SMS | Confirmation and due date | P0 |
| Preparing, ready, out for delivery, delivered, collected | Email, SMS or WhatsApp, in-app | Status, rider name and ETA, pickup code | P0 |
| Delay or change notice | Email, SMS | What changed and the new time | P0 |
| Cancellation requested, approved, rejected; refund issued; store credit received | Email, in-app | Decision, amounts, where the money goes | P0 |
| Order auto-closed; please confirm receipt | Email, in-app | Prompt to confirm or report a problem | P0 |
| Review request | Email, in-app | Rating link | P1 |
| Birthday or special-date reminder | Email, SMS | Offer to order | P1 |
| Abandoned cart or unpaid order expiring | Email | Resume link | P1 |
| Marketing campaigns (opt-in only) | Email, SMS | Promotion | P2 |

### 14.2 Staff and platform notifications
| Event | Recipients | Channel |
|---|---|---|
| New web order, new assisted order | Customer Service, Branch Manager | In-app (live), optional email |
| Bank transfer proof uploaded | Customer Service, Finance | In-app, badge |
| Cancellation request, change request, issue reported | Customer Service, Branch Manager | In-app, email |
| Refund or expense awaiting approval | Finance, Owner | In-app, email |
| Ticket assigned, urgent flag set, remake ordered | Baker, Decorator, Production Manager | In-app |
| Cake ready for collection check | Collection Officer | In-app |
| Cake signed out, delivery assigned, delivery failed | Logistics, Rider | In-app, SMS to rider |
| Order late or at risk | Branch Manager | In-app, email |
| Low stock, PO due, transfer in transit | Store Keeper, Branch Manager | In-app, email |
| Cash-up variance, period close reminders | Finance, Owner | In-app, email |
| Tenant created, owner invited; domain verified; feature flag changes | Super Admin | In-app |

### 14.3 Preferences
Customers control channels per event type and marketing opt-in (CD-15). Staff control email and in-app per event type (AL-02). Required operational messages (verification, receipts) cannot be switched off.

---

## 15. System pages (Surface 8)

| ID | Page | When | Content |
|---|---|---|---|
| SY-01 | **Unknown domain** | Host is not mapped to any tenant | Platform logo, "This shop isn't set up yet." Short explanation and a contact link. No tenant information. |
| SY-02 | **Shop unavailable (suspended tenant)** | Tenant suspended | Tenant logo if available, "This shop is temporarily unavailable. Please check back soon." Contact details (if provided). Staff sign-in shows an explanation. |
| SY-03 | **Maintenance** | Planned downtime | What is happening, expected return time, status link. |
| SY-04 | **404 Not found** | Bad URL, removed product, unpublished page | Search box, popular categories, back to home (tenant themed on tenant hosts). |
| SY-05 | **403 Forbidden** | Staff opens a page without permission | "You don't have access to this page" and who to ask. |
| SY-06 | **500 and offline** | Server or network failure | Friendly message, retry, support route; offline variant for rider view. |
| SY-07 | **Session expired** | Token expired | Sign in again with return to same place; cart or unsaved work preserved where possible. |
| SY-08 | **Cookies and consent** | First visit if required | Banner with accept and manage preferences. |
| SY-09 | **Impersonation banner** | Super Admin or Support acting inside a tenant | See 2.3. |

---

## 16. Printed and downloadable documents

Design each as a **tenant-branded print layout** with print stylesheets: A4 and A5 for documents, **thermal 80 mm** for slips, high contrast, black and white friendly, QR and barcode elements, page numbering, and a PDF export.

| ID | Document | Who prints it | Contents |
|---|---|---|---|
| PD-01 | **Order slip and label** (A5 and thermal) | Collection Officer | Tenant logo, **order number large**, **QR and barcode**, customer name and phone, **"PICKUP at [branch]" or "DELIVERY to [address] from [branch]"**, requested date and time slot, **items with size, variety, colour**, add-ons, **message on cake (large)**, design notes, **allergens (bold)**, balance due or "PAID", collection officer name and time, signature box. Each print is logged. |
| PD-02 | **Invoice** | Customers (download), staff | Tenant details, invoice number, order number, items with options, totals (subtotal, discount, delivery, tax, total), payments received, balance, terms. |
| PD-03 | **Receipt** | Customers, staff | Payment reference, method, amount, date, order link. |
| PD-04 | **Credit note** | Customers, Finance | Refund or cancellation details. |
| PD-05 | **Daily bake sheet** | Production | Branch, date, aggregated items (product, size, variety, count), then per-ticket detail with messages and allergens. |
| PD-06 | **Delivery route list** | Logistics, Rider | Rider, date, stops in order with address, phone, items, notes, balance to collect. |
| PD-07 | **Purchase order** | Store Keeper | Supplier, lines, quantities, expected date. |
| PD-08 | **Stock transfer note** | Store Keeper | From, to, items, quantities, confirmation boxes. |
| PD-09 | **Cash-up report** | Finance, Branch Manager | Expected, counted, variance, notes, signatures. |
| PD-10 | **Report exports** | All with report access | Branded header, filters used, tables and charts, generated by and time. |

---

## 17. Key user flows (design these as end-to-end prototypes)

For each flow, design the happy path and the listed edge cases.

### F1. Visitor to paid order (most important)
1. Visitor lands on `xyz.localhost` home, browses a category, filters by price.
2. Opens a product, chooses **variety, colour, size**, adds a message, chooses **Delivery**, enters an address, sees the fee and the eligible branches, picks a date and slot.
3. Adds to cart, reviews the cart (notices, coupon).
4. Presses Checkout, **sign-in gate** appears: registers (or signs in, or joins from an existing account); cart merges; returns to checkout.
5. Confirms details, chooses payment (card, bank transfer, deposit, store credit), places the order.
6. Success page, then dashboard shows the order immediately.
*Edge cases:* slot taken during checkout; price changed after sign-in; payment declined; gateway timeout; user closes the tab mid-payment; existing platform account; cart conflict on merge; OTP not received; guest checkout enabled.

### F2. Assisted order (phone or WhatsApp)
Customer Service searches or creates the customer, picks channel, builds the order with the same option logic, chooses fulfilment, branch, date and slot (capacity visible), records payment or sends a payment link, saves. *Edge cases:* duplicate customer; capacity full (suggest next slot or another branch); partial payment; editing after production started (blocked with reason).

### F3. Order through the kitchen to the customer
Payment confirmed, order **Confirmed**, tickets created. Baker moves ticket Queued to Baking to Cooling to Decorating to Ready. All tickets ready moves the order to **Quality check**. Collection Officer checks against the checklist, prints the slip, **signs out**. Pickup: customer collects (code, balance cleared). Delivery: Logistics assigns a rider, rider delivers with proof. *Edge cases:* failed check returns to production (remake with reason); damaged layer reported by baker; urgent flag; balance due at collection; rider fails delivery and dispatch reschedules.

### F4. Bank transfer verification
Customer chooses transfer, sees account details and reference, uploads proof (or later). Order enters **Payment review**. Customer Service or Finance opens the inbox, views proof, confirms or rejects with reason. Customer is notified; order becomes Confirmed or returns to awaiting payment. *Edge cases:* wrong amount, unreadable proof, duplicate proof, late confirmation after slot lost.

### F5. Customer cancels
Customer opens an order, taps Cancel, sees the **refund quote** (fee, destination, policy), enters a reason, confirms; instant cancel if allowed, otherwise a **request** goes to staff who approve or reject with a note. Refund appears in transactions. *Edge cases:* inside cut-off window; after production starts; ready or out for delivery (not allowed, offer support); partially paid; refund to store credit.

### F6. Close order and review
After Delivered or Collected the customer is prompted to **confirm receipt**; reports a problem instead if needed (pauses auto-close); closed orders ask for a review; unclosed orders auto-close after the tenant's window and the customer is told. *Edge cases:* problem reported after auto-close; review moderation.

### F7. Multi-tenant customer
A customer with an account at XYZ visits `abc.localhost`, signs in with the same credentials, sees the "Join ABC" step, joins, and sees an empty dashboard. In the hub, they see both shops and jump between them with single sign-on. They change their phone number once (applies to both) but keep different addresses. They leave ABC without affecting XYZ. *Edge cases:* expired or reused single sign-on code; email exists on the platform but not verified.

### F8. Tenant onboarding (Super Admin)
Super Admin signs in on the master host, creates a tenant with owner, domain, branding and plan, sees the provisioning result, opens the new storefront, and later suspends or reactivates it. *Edge cases:* duplicate slug or domain; domain not verified; invitation not accepted; suspended tenant's customers and staff see the right pages.

### F9. Impersonation
Support starts an impersonation with a reason and duration, sees the banner everywhere, investigates, ends the session; every action is in the audit log.

### F10. Owner sets up the business
Owner accepts the invitation, brands the shop, adds branches (hours, capacity, zones, slots), creates categories and products with options and branch availability, sets payments and policies, invites staff with roles, previews the storefront, and publishes.

### F11. Daily finance
Finance confirms payments, reviews and approves refunds and expenses, closes each branch's cash-up, reconciles a bank statement, closes the period; Owner can reopen with a reason.

### F12. Inventory
Store Keeper receives a purchase order (partial receipt), transfers stock between branches (sender and receiver confirmation), records wastage, runs a stock count and approves adjustments; low-stock alerts trigger reorders.

---

## 18. Edge cases and error catalogue (design the message and the recovery for each)

| Area | Situation | Expected UX |
|---|---|---|
| Catalog | Product not available at the chosen branch | Explain and offer branches that can make it |
| Catalog | Option value disabled at a branch | Show disabled with reason; auto-clear selection if it becomes invalid |
| Availability | Date fully booked, branch closed, lead time not met | Explain on the date; suggest earliest available |
| Availability | Slot taken between selection and payment | Friendly message, offer next slots, keep cart |
| Cart | Item price changed or item removed | Notice with before and after; require acknowledgement at checkout |
| Cart | Branch or fulfilment conflict on merge | Choose which cart to keep |
| Checkout | Payment declined | Clear reason, retry, other method; order stays unpaid |
| Checkout | Gateway timeout or double click | Idempotent; show "checking payment", never charge twice |
| Checkout | Bank transfer, no proof yet | Pending page with reminder; order expires per tenant rule (warn the customer) |
| Auth | Wrong password, locked account, OTP expired | Generic safe messages, lockout countdown, resend |
| Auth | Email exists on platform, new tenant | Join step, not a duplicate account |
| Orders | Edit blocked after production starts | Disabled with reason and alternative (contact, request) |
| Orders | Cancel not allowed | Explain; offer support or report a problem |
| Orders | Two staff edit the same order | Conflict dialog with who and when |
| Production | Ticket remake | Reason required; order status and customer message updated |
| Collection | Check fails | Reason required; returns to production; customer informed of delay if due time is affected |
| Collection | Pickup with balance due | Release blocked until paid |
| Logistics | Rider unreachable or delivery fails | Failed reason, reschedule flow, customer notice |
| Finance | Posting in a locked period | Blocked with explanation and who can reopen |
| Finance | Refund exceeds amount paid | Blocked, shows the maximum |
| Finance | Reconciliation mismatch | Highlight differences, manual match |
| Inventory | Transfer received short | Record discrepancy and reason |
| Tenant | Domain unverified, SSL pending | Status messages in console |
| Tenant | Suspended | Storefront and staff pages explain |
| Permissions | User opens a link they cannot access | 403 page with guidance |
| Network | Rider offline | Banner, queued actions, sync indicator |
| Data | Very long names, long messages, many items, large images | Truncation rules with tooltips; never truncate message on cake or allergens |
| Data | Missing product image | Branded placeholder |
| Data | Currency or time zone different from default | All formats follow tenant settings |

---

## 19. Key forms reference (fields and validation)

| Form | Fields | Validation and notes |
|---|---|---|
| Customer registration | Name, email, phone, password or OTP, terms, marketing opt-in | Email format and uniqueness message; phone E.164 with Nigerian default; password strength meter |
| Delivery address | Label, recipient name, phone, state, area (LGA), street, landmark, delivery note, map pin (optional) | Required: state, area, street, phone; area decides delivery zone and fee |
| Product (General) | Name, slug, short and long description, SKU, lead time (hours), production units, active, featured, message on cake allowed and max length, reference image allowed, allergens | Slug unique per tenant; lead time numeric |
| Option group and value | Kind, selection type, display style, required, values (label, colour hex or swatch image, price delta, production units, default, active, branch restrictions, image) | At least one value; one default for single select |
| Assisted order | Customer (lookup or new), channel, items with options, branch, fulfilment, address, date, slot, discount, payment, notes | Capacity check before save; phone required |
| Cancellation | Reason (list plus free text), confirmation | Reason required |
| Issue report | Type, description, photos, preferred resolution | Description required; up to 5 photos |
| Bank transfer proof | Image or PDF, amount, bank reference | File type and size limits; preview |
| Refund request | Payment, amount, reason, destination | Cannot exceed remaining amount |
| Expense | Branch, category, amount, date, vendor, receipt | Receipt recommended; limit triggers approval |
| Cash-up | Branch, date, counted amount (optional denominations), notes | Variance shown live |
| Branch | Name, code, address, map pin, phone, email, pickup and delivery toggles, active | Code unique |
| Delivery zone | Name, areas or map polygon, fee, free-delivery threshold, minimum order, branches | Overlaps flagged |
| Coupon | Code, type, value, validity, limits, minimum, scope | Code unique; dates valid |
| Staff invitation | Name, email, roles, branches | Cannot grant permissions you lack |
| Tenant wizard | Name, slug, country, time zone, currency, owner, domain, branding, plan, flags | Live uniqueness checks for slug and domain |
| Theme | Colours, fonts, radius, logos, banners | Contrast validation with auto-suggest |

---

## 20. Analytics and instrumentation (design should leave room for these)

Key events to instrument (storefront and dashboard): view category, apply filter, view product, select option (by group), change fulfilment or branch, add to cart, begin checkout, see sign-in gate, sign in or register, choose payment method, payment success or failure, order placed, view order, cancel, confirm receipt, report problem, reorder, leave review. Back-office: time to complete assisted order, tickets advanced, checks passed or failed, deliveries completed. Funnels: product view to add to cart to checkout to paid. Add a consent-aware analytics approach (SY-08).

---

## 21. Deliverables, handoff and sequencing

### 21.1 What the designer delivers
1. **Foundations:** design tokens (colour roles, type, spacing, radius, elevation), grid, iconography, imagery guidance, and the two sample tenant themes (XYZ, ABC) proving the theming model.
2. **Component library** with all states and responsive behaviour (section 5.2).
3. **Screens** for every ID in sections 8 to 16:
   - storefront, auth and customer dashboard at **mobile, tablet and desktop**;
   - back-office at **desktop and tablet** (phone for Rider, Production Staff and light actions);
   - platform console and hub at **desktop** (hub also mobile).
4. **States** for every screen (section 6.1) and the **edge cases** in section 18.
5. **Clickable prototypes** of flows F1, F2, F3, F5, F7 and F8 at minimum.
6. **Print and message designs** (sections 14 and 16).
7. **Content spec:** microcopy for key messages, empty states, errors, policies, email and SMS templates (Appendix C is a starting point).
8. **Accessibility annotations** (focus order, labels, contrast results for both sample themes).
9. **Handoff:** named frames using screen IDs, component specs, tokens exported for development, redlines for tricky components (option picker, date and slot picker, branch picker, theme editor, kanban, permission matrix).

### 21.2 Suggested sequence
| Milestone | Scope | Priority |
|---|---|---|
| M1 | Foundations, theming model, storefront core (home, listing, product, cart, checkout, success), auth screens, system pages | P0 |
| M2 | Customer dashboard (overview, orders, order detail, cancel and close flows, transactions), customer messages | P0 |
| M3 | Back-office shell, Customer Service (orders, assisted entry, payments inbox, requests), catalog and settings | P0 |
| M4 | Operations: production (board, tickets, bake sheet), collection, logistics, rider view, print documents | P0 |
| M5 | Finance and reports, Owner and Branch Manager dashboards | P0 |
| M6 | Platform console, customer hub, tenant wizard, impersonation | P0 (minimal) and P2 (rest) |
| M7 | Inventory, marketing and CMS, reviews and care, extra notification channels | P1 |
| M8 | Polish, accessibility audit, responsive QA, design QA of built screens | all |

### 21.3 Design QA checklist (used on built screens)
Matches tokens; all states present; keyboard and screen reader pass; contrast pass for both sample themes; mobile layout pass; copy approved; tenant isolation (two-tenant test) pass; print layouts verified on A5 and thermal.

---

## 22. Open questions and decisions needed

1. **Fulfilment and location prompt:** ask once on first visit and remember, or only on the product page and cart?
2. **Dark mode:** needed for the back-office? For the storefront?
3. **Offline support** for riders and production staff: view-only cache, or queued actions?
4. **Maps:** which provider for address entry, zone editor and "open in maps" links?
5. **Social sign-in:** Google only, others, or none?
6. **Guest checkout:** off by default per tenant; is the guest flow part of the first release design?
7. **Request change after production starts:** allowed, or support only?
8. **Wishlist, loyalty points, gift cards:** in scope later?
9. **Multi-language and RTL:** English only at launch?
10. **"Powered by" link** on tenant storefronts?
11. **Message-on-cake preview:** show a visual preview of the writing on the cake?
12. **Tenant brand colour in the back-office:** accent only, or fuller theming?
13. **Push notifications / installable web app** for riders and staff?
14. **Delete tenant** from the console, or suspend only?
15. **Reviews:** photos allowed? Only verified buyers? Staff replies public?
16. **Receipts and invoices:** VAT invoice requirements and numbering format.
17. **Customer-to-staff chat:** support tickets only, or live chat or WhatsApp integration?
18. **Seasonal themes** (Valentine's, Christmas) for storefront banners and home layout?

---

## 23. Glossary
| Term | Meaning |
|---|---|
| Tenant | A business using the platform, with its own domain, brand, branches, staff, customers and data |
| Master tenant | The tenant that hosts the platform console (`localhost` in development) |
| Branch | A physical location of a tenant that bakes, sells and dispatches |
| Brand (sub-brand) | Optional grouping inside a tenant, for example appetizers or ice cream |
| Membership | A customer's relationship with one tenant |
| Option group, option value | A choice on a product such as Size with values 6, 8 and 10 inch |
| Variety | The type or flavour choice of a product |
| Add-on | An extra item sold with a product (candles, balloons) |
| Lead time | Minimum notice a product needs before the requested date |
| Production unit | Capacity measure used to limit how much a branch can bake per day |
| Time slot | A pickup or delivery window on a date |
| Fulfilment | Pickup or Delivery by rider |
| Assisted order | An order keyed in by staff for a phone, WhatsApp, Instagram or walk-in customer |
| Production ticket | A task for baking and decorating one order item |
| Bake sheet | Aggregated list of what to bake for a branch and date |
| Collection | The quality check and sign-out of a finished cake against its order |
| Order slip | The printed label with order and cake details |
| Sign-out | Recording that the Collection Officer verified and released the cake |
| Deposit and balance | Part payment up front and the remainder before collection |
| Store credit (wallet) | A tenant-specific balance created by refunds or credits |
| Cut-off | Time limit after which an order counts for the next day, or after which a customer cannot instantly cancel |
| Close order | The customer confirming receipt so the order becomes Completed |
| Impersonation | A platform user temporarily acting as a tenant user, fully audited |
| Hub | The "My Cake Shops" page on the master host |

---

## Appendix A. Screens by priority and build phase
| Prefix | Area | Priority | Build phase |
|---|---|---|---|
| ST, AU | Storefront and customer auth | P0 | 1 to 2 |
| CD | Customer dashboard | P0 | 2 (basic), 3b (full) |
| OR, PR, CL, LG, RD | Orders, production, collection, logistics, rider | P0 | 3 |
| CT, BS, US | Catalog, settings, people | P0 | 1 and 3 |
| FN, RP | Finance and reports | P0 | 4 |
| PL (minimal), HB, SY | Console basics, hub, system pages | P0 | 0, 3b, 4b |
| IV, MK, CC | Inventory, marketing, care | P1 | 5 |
| PL (full), AL | Full console, audit | P2 | 6 |
| PD, notifications | Print and messages | P0 to P1 | 2 to 5 |

## Appendix B. Demo tenants and hosts (for mock content)
| Host | Tenant | Look and feel | Notes |
|---|---|---|---|
| `localhost` | Master tenant | Neutral platform brand | Super Admin login and console |
| `xyz.localhost` | **XYZ Cakes & Pastries** | Warm and celebratory: blush pink, cream, chocolate brown, rounded buttons | Branches: Lekki, Ikeja, Victoria Island |
| `abc.localhost` | **ABC Bakery & Confectionery** | Classic and confident: deep green, gold, off-white, sharper corners | Branches: Surulere, Yaba, Ajah |

## Appendix C. Starter microcopy
| Where | Copy |
|---|---|
| Empty orders | "No orders yet. Your first cake is a few taps away." (Button: Start shopping) |
| Empty cart | "Your cart is empty. Let's find something sweet." |
| Sign-in gate | "Sign in or create an account to complete your order. We've saved your cart." |
| Join business | "Welcome to {business}. Use your existing account to join." |
| Slot unavailable | "That time was just taken. Here are the next available slots." |
| Price changed | "The price changed after you switched branch: {old} to {new}." |
| Cancel blocked | "We've already started preparing this order, so you can't cancel it here. You can send a cancellation request." |
| Cancel quote | "You'll get {amount} back as {destination}. A {fee} cancellation fee applies." |
| Bank transfer | "Transfer {amount} to the account below and upload your proof. We'll confirm within {time}." |
| Confirm receipt | "Did everything arrive as expected?" (Yes, close order / Report a problem) |
| Impersonation | "You are acting as {user} in {tenant}. Session ends in {time}." |
| Suspended shop | "This shop is temporarily unavailable. Please check back soon." |
| Unknown domain | "This shop isn't set up yet." |
| Permission blocked | "You don't have access to this. Ask {owner role} for access." |

## Appendix D. Sample data for realistic mock-ups
**XYZ Cakes & Pastries (illustrative)**
| Category | Products (price from) | Options |
|---|---|---|
| Birthday Cakes | Classic Chocolate Cake ₦18,000; Red Velvet Cake ₦20,000; Vanilla Berry Cake ₦19,000 | Variety: Chocolate, Red velvet, Vanilla; Colour: Blush, Ivory, Gold, Sky blue; Size: 6 inch (serves 8), 8 inch (serves 12), 10 inch (serves 20), +₦0, +₦6,000, +₦14,000 |
| Wedding Cakes | Two-Tier Elegance ₦120,000; Three-Tier Classic ₦220,000 | Tiers, flavour per tier, colour theme |
| Cupcakes | Cupcake Box of 6 ₦9,000; Box of 12 ₦17,000 | Variety: Vanilla, Chocolate, Strawberry; Colour: pastel set |
| Pastries | Meat Pie ₦1,500; Sausage Roll ₦1,200; Croissant ₦2,000 | Pack size |
| Small Chops (Appetizers) | Party Platter ₦25,000; Spring Roll Box ₦8,000 | Quantity bands |
| Ice Cream | Vanilla Tub ₦6,000; Strawberry Tub ₦6,000 | Size: 500 ml, 1 L |
**ABC Bakery & Confectionery (illustrative)**
| Category | Products (price from) |
|---|---|
| Celebration Cakes | Lemon Drizzle ₦16,000; Coconut Cream ₦21,000; Carrot Cake ₦18,500 |
| Cheesecakes | Strawberry Cheesecake ₦14,000; Oreo Cheesecake ₦15,500 |
| Bread and Rolls | Sliced Bread ₦2,200; Butter Rolls pack ₦1,800 |
| Cookies and Brownies | Cookie Box ₦6,500; Brownie Box ₦7,500 |
| Pastries | Doughnut Box ₦6,000; Danish Pastry ₦2,500 |
| Gifts and Hampers | Birthday Hamper ₦35,000; Corporate Gift Box ₦45,000 |
**Sample customers:** Ada Okonkwo (new, phone +234 801 234 5678), Tunde Bello (returning, two shops, store credit ₦3,000), Mrs Ngozi Eze (corporate, balance due).
**Sample orders to mock every state:** CC-2026-000101 Awaiting payment; 000102 Payment under review (bank transfer, proof attached); 000103 Confirmed with deposit paid (balance ₦9,000); 000104 Being prepared (urgent); 000105 Final checks; 000106 Ready for pickup (Lekki); 000107 On the way (rider Musa, ETA 3:40 PM); 000108 Delivered awaiting confirmation; 000109 Completed with review; 000110 Cancelled with refund to store credit; 000111 Cancellation requested; 000112 Issue open (damaged layer).
**Sample staff:** Owner Mrs Okafor, Finance Chioma Eze, Branch Managers Emeka (Lekki) and Tolu (Ikeja), Customer Service Bola, Production Manager Chef Ngozi, Baker Sade, Decorator Kemi, Collection Ifeanyi, Logistics Kunle, Riders Musa and Sani, Store Keeper Hauwa, Marketing Femi.
