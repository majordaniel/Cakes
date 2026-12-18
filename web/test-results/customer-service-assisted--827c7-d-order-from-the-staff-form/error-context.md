# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: customer-service-assisted-order.spec.ts >> xyz.localhost Customer Service creates an assisted order from the staff form
- Location: tests\customer-service-assisted-order.spec.ts:9:7

# Error details

```
Test timeout of 90000ms exceeded.
```

# Page snapshot

```yaml
- generic [active] [ref=f2e1]:
  - generic [ref=f2e2]:
    - complementary [ref=f2e3]:
      - link "C CakeShop Workspace" [ref=f2e5] [cursor=pointer]:
        - /url: /admin
        - generic [ref=f2e6]: C
        - generic [ref=f2e7]: CakeShop Workspace
      - navigation "Admin navigation" [ref=f2e8]:
        - link "Overview" [ref=f2e9] [cursor=pointer]:
          - /url: /admin
        - link "Orders" [ref=f2e10] [cursor=pointer]:
          - /url: /admin/orders
        - link "Assisted Order Entry" [ref=f2e11] [cursor=pointer]:
          - /url: /admin/orders/new
        - link "Payments" [ref=f2e12] [cursor=pointer]:
          - /url: /admin/payments
        - link "Refunds" [ref=f2e13] [cursor=pointer]:
          - /url: /admin/refunds
        - link "Reports" [ref=f2e14] [cursor=pointer]:
          - /url: /admin/reports
        - link "Customer requests" [ref=f2e15] [cursor=pointer]:
          - /url: /admin/order-requests
        - link "Production" [ref=f2e16] [cursor=pointer]:
          - /url: /admin/production
        - link "Collection" [ref=f2e17] [cursor=pointer]:
          - /url: /admin/collection
        - link "Logistics" [ref=f2e18] [cursor=pointer]:
          - /url: /admin/logistics
        - link "Products" [ref=f2e19] [cursor=pointer]:
          - /url: /admin/products
        - link "Customers" [ref=f2e20] [cursor=pointer]:
          - /url: /admin/customers
        - link "Customer care" [ref=f2e21] [cursor=pointer]:
          - /url: /admin/customer-care
        - link "Reviews" [ref=f2e22] [cursor=pointer]:
          - /url: /admin/reviews
        - link "Notifications" [ref=f2e23] [cursor=pointer]:
          - /url: /admin/notifications
      - paragraph [ref=f2e25]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f2e26]:
      - banner [ref=f2e27]:
        - generic [ref=f2e28]: Business workspace
        - link "View shop" [ref=f2e29] [cursor=pointer]:
          - /url: /
      - main [ref=f2e30]:
        - generic [ref=f2e31]:
          - generic [ref=f2e32]:
            - paragraph [ref=f2e33]: Phone, social and walk-in sales
            - heading "Assisted order entry" [level=1] [ref=f2e34]
          - status [ref=f2e35]: Order ASSISTED-0001 created.
          - generic [ref=f2e36]:
            - paragraph [ref=f2e37]: ASSISTED-0001 is ready.
            - link "Open order" [ref=f2e39] [cursor=pointer]:
              - /url: /admin/orders/8a444444-4444-4444-8444-444444444444
          - generic [ref=f2e40]:
            - generic [ref=f2e41]:
              - heading "Customer" [level=2] [ref=f2e42]
              - generic [ref=f2e43]:
                - text: Find existing customer
                - textbox "Find existing customer" [ref=f2e44]:
                  - /placeholder: Name, phone or email
              - generic [ref=f2e45]:
                - generic [ref=f2e46]:
                  - text: Customer name
                  - textbox "Customer name" [ref=f2e47]: Walk-in test customer
                - generic [ref=f2e48]:
                  - text: Phone
                  - textbox "Phone" [ref=f2e49]: "+2348012345678"
                - generic [ref=f2e50]:
                  - text: Email
                  - textbox "Email" [ref=f2e51]
            - generic [ref=f2e52]:
              - heading "Fulfilment" [level=2] [ref=f2e53]
              - generic [ref=f2e54]:
                - generic [ref=f2e55]:
                  - text: Branch
                  - combobox "Branch" [ref=f2e56]:
                    - option "xyz.localhost Central" [selected]
                - generic [ref=f2e57]:
                  - text: Fulfilment
                  - combobox "Fulfilment" [ref=f2e58]:
                    - option "Pickup" [selected]
                    - option "Delivery"
                - generic [ref=f2e59]:
                  - text: Channel
                  - combobox "Channel" [ref=f2e60]:
                    - option "Phone" [selected]
                    - option "WhatsApp"
                    - option "Instagram"
                    - option "WalkIn"
            - generic [ref=f2e61]:
              - heading "Cake" [level=2] [ref=f2e62]
              - generic [ref=f2e63]:
                - generic [ref=f2e64]:
                  - text: Product
                  - combobox "Product" [ref=f2e65]:
                    - option "Choose product"
                    - option "Celebration cake · ₦25,000" [selected]
                - generic [ref=f2e66]:
                  - text: Quantity
                  - spinbutton "Quantity" [ref=f2e67]: "1"
              - generic [ref=f2e68]:
                - text: Message on cake
                - textbox "Message on cake" [ref=f2e69]
              - generic [ref=f2e70]:
                - text: Design notes
                - textbox "Design notes" [ref=f2e71]
            - generic [ref=f2e72]:
              - heading "Date and time" [level=2] [ref=f2e73]
              - generic [ref=f2e74]:
                - generic [ref=f2e75]:
                  - text: Requested date
                  - textbox "Requested date" [ref=f2e76]: 2026-12-21
                - generic [ref=f2e77]:
                  - text: Available slot
                  - combobox "Available slot" [ref=f2e78]:
                    - option "Choose date first"
                    - option "10:00–11:00 · 6 units left" [selected]
            - generic [ref=f2e79]:
              - heading "Payment and notes" [level=2] [ref=f2e80]
              - generic [ref=f2e82]:
                - text: Record payment
                - combobox "Record payment" [ref=f2e83]:
                  - option "No payment now" [selected]
                  - option "Cash"
                  - option "Pos"
                  - option "BankTransfer"
                  - option "Gateway"
              - generic [ref=f2e84]:
                - text: Internal notes
                - textbox "Internal notes" [ref=f2e85]
              - paragraph [ref=f2e86]: "Estimated item total: ₦25,000. Final total is calculated by the server."
            - generic [ref=f2e87]:
              - button "Create order" [ref=f2e88]
              - link "Cancel" [ref=f2e89] [cursor=pointer]:
                - /url: /admin/orders
  - button "Open Next.js Dev Tools" [ref=f2e95] [cursor=pointer]
  - alert [ref=f2e99]
```