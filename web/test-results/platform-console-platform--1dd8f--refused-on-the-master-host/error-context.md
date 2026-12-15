# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: platform-console.spec.ts >> platform admin creates a tenant storefront and tenant staff are refused on the master host
- Location: tests\platform-console.spec.ts:3:5

# Error details

```
Test timeout of 120000ms exceeded.
```

# Page snapshot

```yaml
- generic [ref=e2]:
  - banner [ref=e3]:
    - link "C CakeShop Platform" [ref=e4] [cursor=pointer]:
      - /url: /platform
      - generic [ref=e5]: C
      - generic [ref=e6]: CakeShop Platform
    - button "Sign out" [ref=e7]
  - generic [ref=e8]:
    - complementary [ref=e9]:
      - navigation "Platform navigation" [ref=e10]:
        - generic [ref=e11]:
          - paragraph [ref=e12]: Later
          - generic [ref=e13]:
            - generic [ref=e14]: System health
            - generic [ref=e15]: Coming in Phase 6
          - generic [ref=e16]:
            - generic [ref=e17]: Settings
            - generic [ref=e18]: Coming in Phase 6
    - main [ref=e19]:
      - generic [ref=e20]:
        - generic [ref=e21]:
          - paragraph [ref=e22]: Platform administration
          - heading "Super Admin sign in" [level=1] [ref=e23]
          - paragraph [ref=e24]: Sign in with your platform administrator account.
        - generic [ref=e25]:
          - generic [ref=e26]:
            - text: Work email
            - textbox "Work email" [ref=e27]: owner@tenant.test
          - generic [ref=e28]:
            - text: Password
            - textbox "Password" [active] [ref=e29]: TenantPassword!234
          - button "Sign in" [disabled]
```