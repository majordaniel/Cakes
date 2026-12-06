# PART F — USER STORIES BY ROLE

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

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
