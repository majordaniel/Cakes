# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: cross-tenant-role-walkthroughs.spec.ts >> shared customer's order lists remain tenant-specific
- Location: tests\cross-tenant-role-walkthroughs.spec.ts:70:5

# Error details

```
Test timeout of 120000ms exceeded.
```

# Page snapshot

```yaml
- generic [ref=e2]:
  - banner [ref=e3]:
    - generic [ref=e4]:
      - link "CakeShop" [ref=e5] [cursor=pointer]:
        - /url: /
      - navigation [ref=e6]:
        - link "Shop" [ref=e7] [cursor=pointer]:
          - /url: /shop
        - link "Cart, 0 items" [ref=e8] [cursor=pointer]:
          - /url: /cart
          - text: Cart
          - generic [ref=e9]: "0"
        - link "Sign in" [ref=e10] [cursor=pointer]:
          - /url: /login
  - status [ref=e11]:
    - generic [ref=e12]: Preparing your storefront…
```