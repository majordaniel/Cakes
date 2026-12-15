# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: finance-report-journeys.spec.ts >> a locked period rejects confirmation of a backdated bank payment
- Location: tests\finance-report-journeys.spec.ts:133:5

# Error details

```
Test timeout of 120000ms exceeded.
```

# Page snapshot

```yaml
- generic [ref=e2]:
  - complementary [ref=e3]:
    - link "C CakeShop Workspace" [ref=e5] [cursor=pointer]:
      - /url: /admin
      - generic [ref=e6]: C
      - generic [ref=e7]: CakeShop Workspace
    - navigation "Admin navigation" [ref=e8]:
      - link "Overview" [ref=e9] [cursor=pointer]:
        - /url: /admin
      - link "Orders" [ref=e10] [cursor=pointer]:
        - /url: /admin/orders
      - link "Payments" [ref=e11] [cursor=pointer]:
        - /url: /admin/payments
      - link "Refunds" [ref=e12] [cursor=pointer]:
        - /url: /admin/refunds
      - link "Expenses" [ref=e13] [cursor=pointer]:
        - /url: /admin/expenses
      - link "Cash-up" [ref=e14] [cursor=pointer]:
        - /url: /admin/cash-ups
      - link "Ledger" [ref=e15] [cursor=pointer]:
        - /url: /admin/ledger
      - link "Reconciliation" [ref=e16] [cursor=pointer]:
        - /url: /admin/reconciliation
      - link "Tax summary" [ref=e17] [cursor=pointer]:
        - /url: /admin/tax
      - link "Outstanding balances" [ref=e18] [cursor=pointer]:
        - /url: /admin/outstanding
      - link "Period close" [ref=e19] [cursor=pointer]:
        - /url: /admin/periods
      - link "Reports" [ref=e20] [cursor=pointer]:
        - /url: /admin/reports
      - link "Products" [ref=e21] [cursor=pointer]:
        - /url: /admin/products
      - link "Inventory" [ref=e22] [cursor=pointer]:
        - /url: /admin/inventory
      - link "Customers" [ref=e23] [cursor=pointer]:
        - /url: /admin/customers
      - link "Customer care" [ref=e24] [cursor=pointer]:
        - /url: /admin/customer-care
      - link "Notifications" [ref=e25] [cursor=pointer]:
        - /url: /admin/notifications
    - paragraph [ref=e26]: Your workspace is tailored to your role and assigned permissions.
  - generic [ref=e27]:
    - banner [ref=e28]:
      - generic [ref=e29]: Business workspace
      - link "View shop" [ref=e30] [cursor=pointer]:
        - /url: /
    - main [ref=e31]:
      - generic [ref=e32]:
        - generic [ref=e33]:
          - generic [ref=e34]:
            - paragraph [ref=e35]: Finance
            - heading "Period close" [level=1] [ref=e36]
          - navigation "Finance pages" [ref=e37]:
            - link "Refunds" [ref=e38] [cursor=pointer]:
              - /url: /admin/refunds
            - link "Expenses" [ref=e39] [cursor=pointer]:
              - /url: /admin/expenses
            - link "Cash-up" [ref=e40] [cursor=pointer]:
              - /url: /admin/cash-ups
            - link "Ledger" [ref=e41] [cursor=pointer]:
              - /url: /admin/ledger
            - link "Reconciliation" [ref=e42] [cursor=pointer]:
              - /url: /admin/reconciliation
            - link "Tax summary" [ref=e43] [cursor=pointer]:
              - /url: /admin/tax
            - link "Outstanding balances" [ref=e44] [cursor=pointer]:
              - /url: /admin/outstanding
            - link "Period close" [ref=e45] [cursor=pointer]:
              - /url: /admin/periods
        - status [ref=e46]: Loading branches
        - generic [ref=e47]:
          - generic [ref=e48]:
            - generic [ref=e49]:
              - text: Start date
              - textbox "Start date" [ref=e50]: 2026-12-01
            - generic [ref=e51]:
              - text: End date
              - textbox "End date" [ref=e52]: 2026-12-15
            - button "Close and lock period" [disabled] [ref=e53]
          - status [ref=e54]: Loading finance data…
```