# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: demo-storefronts.spec.ts >> XYZ and ABC local storefronts show their own distinct products and filters
- Location: tests\demo-storefronts.spec.ts:6:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ }) with timeout 15000ms
  - waiting for getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ })

```

```yaml
- banner:
  - link "XYZ Cakes & Pastries home":
    - /url: /
    - img "XYZ Cakes & Pastries"
    - text: XYZ Cakes & Pastries
  - navigation "Storefront":
    - link "Shop all":
      - /url: /shop
    - link "My orders":
      - /url: /account
    - link "Cart, 0 items":
      - /url: /cart
      - text: Cart 0
    - link "Sign in":
      - /url: /login
  - text: Made to order, finished with care Pickup and local delivery available
- main:
  - paragraph: Baked fresh for your moments
  - heading "The shop" [level=1]
  - paragraph: Explore cakes and pastries made by XYZ Cakes & Pastries.
  - link "Browse all products":
    - /url: /shop
  - navigation "Shop by category":
    - link "Signature Cakes":
      - /url: /category/xyz-signature-cakes
  - region "Store announcements":
    - article:
      - link "XYZ celebration season Make every milestone delicious XYZ celebration season":
        - /url: /products
        - paragraph: XYZ celebration season
        - paragraph: Make every milestone delicious
        - img "XYZ celebration season"
  - paragraph: Handpicked by the bakery
  - heading "Featured cakes" [level=2]
  - link "XYZ Vanilla bean Cake XYZ Vanilla bean Cake From ₦6,500.00":
    - /url: /product/xyz-vanilla-bean-01
    - img "XYZ Vanilla bean Cake"
    - paragraph: XYZ Vanilla bean Cake
    - paragraph: From ₦6,500.00
  - link "XYZ Dark chocolate Cake XYZ Dark chocolate Cake From ₦7,875.00":
    - /url: /product/xyz-dark-chocolate-02
    - img "XYZ Dark chocolate Cake"
    - paragraph: XYZ Dark chocolate Cake
    - paragraph: From ₦7,875.00
  - paragraph: From our kitchen
  - heading "Stories & inspiration" [level=2]
  - link "View all":
    - /url: /blog
  - link "Designing a celebration table A simple guide to pairing cakes, cupcakes and pastries.":
    - /url: /blog/designing-a-celebration-table
    - paragraph: Designing a celebration table
    - paragraph: A simple guide to pairing cakes, cupcakes and pastries.
  - paragraph: Fresh from our kitchen
  - heading "All products" [level=2]
  - paragraph: Choose a favourite, then make it yours with flavours, colours, sizes and delivery options.
  - paragraph:
    - strong: "24"
    - text: products
  - complementary:
    - text: Search products
    - textbox "Search products":
      - /placeholder: Try chocolate, birthday…
    - text: Sort by
    - combobox "Sort by":
      - option "Name" [selected]
      - option "Newest"
      - 'option "Price: low to high"'
      - 'option "Price: high to low"'
    - heading "Filters" [level=2]
    - button "Clear all"
    - group "Categories":
      - text: Categories
      - checkbox "Signature Cakes"
      - text: Signature Cakes
      - checkbox "Celebration Cakes"
      - text: Celebration Cakes
      - checkbox "Cupcakes"
      - text: Cupcakes
      - checkbox "Fresh Pastries"
      - text: Fresh Pastries
      - checkbox "Cookies"
      - text: Cookies
      - checkbox "Seasonal Treats"
      - text: Seasonal Treats
    - group "Price range":
      - text: Price range ₦0 ₦38,125
      - slider "Minimum price": "0"
      - slider "Maximum price": "38000"
      - text: From
      - spinbutton "From": "0"
      - text: To
      - spinbutton "To": "38125"
    - button "Apply filters"
  - region "Products":
    - paragraph: Thoughtfully made, ready to personalise
    - paragraph: Page 1 of 1
    - article:
      - link "XYZ Golden celebration Seasonal Box Made fresh to order XYZ Golden celebration Seasonal Box A locally crafted golden celebration favourite, baked fresh by Seasonal Treats. From ₦38,125.00 Choose":
        - /url: /product/xyz-golden-celebration-24
        - img "XYZ Golden celebration Seasonal Box"
        - paragraph: Made fresh to order
        - heading "XYZ Golden celebration Seasonal Box" [level=3]
        - paragraph: A locally crafted golden celebration favourite, baked fresh by Seasonal Treats.
        - paragraph: From ₦38,125.00
        - text: Choose
    - article:
      - link "XYZ Raspberry rose Seasonal Box Made fresh to order XYZ Raspberry rose Seasonal Box A locally crafted raspberry rose favourite, baked fresh by Seasonal Treats. From ₦36,750.00 Choose":
        - /url: /product/xyz-raspberry-rose-23
        - img "XYZ Raspberry rose Seasonal Box"
        - paragraph: Made fresh to order
        - heading "XYZ Raspberry rose Seasonal Box" [level=3]
        - paragraph: A locally crafted raspberry rose favourite, baked fresh by Seasonal Treats.
        - paragraph: From ₦36,750.00
        - text: Choose
    - article:
      - link "XYZ Coffee walnut Seasonal Box Made fresh to order XYZ Coffee walnut Seasonal Box A locally crafted coffee walnut favourite, baked fresh by Seasonal Treats. From ₦35,375.00 Choose":
        - /url: /product/xyz-coffee-walnut-22
        - img "XYZ Coffee walnut Seasonal Box"
        - paragraph: Made fresh to order
        - heading "XYZ Coffee walnut Seasonal Box" [level=3]
        - paragraph: A locally crafted coffee walnut favourite, baked fresh by Seasonal Treats.
        - paragraph: From ₦35,375.00
        - text: Choose
    - article:
      - link "XYZ Mango passion Seasonal Box Made fresh to order XYZ Mango passion Seasonal Box A locally crafted mango passion favourite, baked fresh by Seasonal Treats. From ₦34,000.00 Choose":
        - /url: /product/xyz-mango-passion-21
        - img "XYZ Mango passion Seasonal Box"
        - paragraph: Made fresh to order
        - heading "XYZ Mango passion Seasonal Box" [level=3]
        - paragraph: A locally crafted mango passion favourite, baked fresh by Seasonal Treats.
        - paragraph: From ₦34,000.00
        - text: Choose
    - article:
      - link "XYZ Peanut butter Biscuit Box Made fresh to order XYZ Peanut butter Biscuit Box A locally crafted peanut butter favourite, baked fresh by Cookies. From ₦32,625.00 Choose":
        - /url: /product/xyz-peanut-butter-20
        - img "XYZ Peanut butter Biscuit Box"
        - paragraph: Made fresh to order
        - heading "XYZ Peanut butter Biscuit Box" [level=3]
        - paragraph: A locally crafted peanut butter favourite, baked fresh by Cookies.
        - paragraph: From ₦32,625.00
        - text: Choose
    - article:
      - link "XYZ Orange blossom Biscuit Box Made fresh to order XYZ Orange blossom Biscuit Box A locally crafted orange blossom favourite, baked fresh by Cookies. From ₦31,250.00 Choose":
        - /url: /product/xyz-orange-blossom-19
        - img "XYZ Orange blossom Biscuit Box"
        - paragraph: Made fresh to order
        - heading "XYZ Orange blossom Biscuit Box" [level=3]
        - paragraph: A locally crafted orange blossom favourite, baked fresh by Cookies.
        - paragraph: From ₦31,250.00
        - text: Choose
    - article:
      - link "XYZ Ginger snap Biscuit Box Made fresh to order XYZ Ginger snap Biscuit Box A locally crafted ginger snap favourite, baked fresh by Cookies. From ₦29,875.00 Choose":
        - /url: /product/xyz-ginger-snap-18
        - img "XYZ Ginger snap Biscuit Box"
        - paragraph: Made fresh to order
        - heading "XYZ Ginger snap Biscuit Box" [level=3]
        - paragraph: A locally crafted ginger snap favourite, baked fresh by Cookies.
        - paragraph: From ₦29,875.00
        - text: Choose
    - article:
      - link "XYZ Double chocolate Biscuit Box Made fresh to order XYZ Double chocolate Biscuit Box A locally crafted double chocolate favourite, baked fresh by Cookies. From ₦28,500.00 Choose":
        - /url: /product/xyz-double-chocolate-17
        - img "XYZ Double chocolate Biscuit Box"
        - paragraph: Made fresh to order
        - heading "XYZ Double chocolate Biscuit Box" [level=3]
        - paragraph: A locally crafted double chocolate favourite, baked fresh by Cookies.
        - paragraph: From ₦28,500.00
        - text: Choose
    - article:
      - link "XYZ Honey almond Bake Box Made fresh to order XYZ Honey almond Bake Box A locally crafted honey almond favourite, baked fresh by Fresh Pastries. From ₦27,125.00 Choose":
        - /url: /product/xyz-honey-almond-16
        - img "XYZ Honey almond Bake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Honey almond Bake Box" [level=3]
        - paragraph: A locally crafted honey almond favourite, baked fresh by Fresh Pastries.
        - paragraph: From ₦27,125.00
        - text: Choose
    - article:
      - link "XYZ Cinnamon sugar Bake Box Made fresh to order XYZ Cinnamon sugar Bake Box A locally crafted cinnamon sugar favourite, baked fresh by Fresh Pastries. From ₦25,750.00 Choose":
        - /url: /product/xyz-cinnamon-sugar-15
        - img "XYZ Cinnamon sugar Bake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Cinnamon sugar Bake Box" [level=3]
        - paragraph: A locally crafted cinnamon sugar favourite, baked fresh by Fresh Pastries.
        - paragraph: From ₦25,750.00
        - text: Choose
    - article:
      - link "XYZ Classic butter Bake Box Made fresh to order XYZ Classic butter Bake Box A locally crafted classic butter favourite, baked fresh by Fresh Pastries. From ₦24,375.00 Choose":
        - /url: /product/xyz-classic-butter-14
        - img "XYZ Classic butter Bake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Classic butter Bake Box" [level=3]
        - paragraph: A locally crafted classic butter favourite, baked fresh by Fresh Pastries.
        - paragraph: From ₦24,375.00
        - text: Choose
    - article:
      - link "XYZ Blueberry crumb Bake Box Made fresh to order XYZ Blueberry crumb Bake Box A locally crafted blueberry crumb favourite, baked fresh by Fresh Pastries. From ₦23,000.00 Choose":
        - /url: /product/xyz-blueberry-crumb-13
        - img "XYZ Blueberry crumb Bake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Blueberry crumb Bake Box" [level=3]
        - paragraph: A locally crafted blueberry crumb favourite, baked fresh by Fresh Pastries.
        - paragraph: From ₦23,000.00
        - text: Choose
    - article:
      - link "XYZ Cookies and cream Cupcake Box Made fresh to order XYZ Cookies and cream Cupcake Box A locally crafted cookies and cream favourite, baked fresh by Cupcakes. From ₦21,625.00 Choose":
        - /url: /product/xyz-cookies-and-cream-12
        - img "XYZ Cookies and cream Cupcake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Cookies and cream Cupcake Box" [level=3]
        - paragraph: A locally crafted cookies and cream favourite, baked fresh by Cupcakes.
        - paragraph: From ₦21,625.00
        - text: Choose
    - article:
      - link "XYZ Banana spice Cupcake Box Made fresh to order XYZ Banana spice Cupcake Box A locally crafted banana spice favourite, baked fresh by Cupcakes. From ₦20,250.00 Choose":
        - /url: /product/xyz-banana-spice-11
        - img "XYZ Banana spice Cupcake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Banana spice Cupcake Box" [level=3]
        - paragraph: A locally crafted banana spice favourite, baked fresh by Cupcakes.
        - paragraph: From ₦20,250.00
        - text: Choose
    - article:
      - link "XYZ Salted caramel Cupcake Box Made fresh to order XYZ Salted caramel Cupcake Box A locally crafted salted caramel favourite, baked fresh by Cupcakes. From ₦18,875.00 Choose":
        - /url: /product/xyz-salted-caramel-10
        - img "XYZ Salted caramel Cupcake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Salted caramel Cupcake Box" [level=3]
        - paragraph: A locally crafted salted caramel favourite, baked fresh by Cupcakes.
        - paragraph: From ₦18,875.00
        - text: Choose
    - article:
      - link "XYZ Pineapple upside-down Cupcake Box Made fresh to order XYZ Pineapple upside-down Cupcake Box A locally crafted pineapple upside-down favourite, baked fresh by Cupcakes. From ₦17,500.00 Choose":
        - /url: /product/xyz-pineapple-upside-down-09
        - img "XYZ Pineapple upside-down Cupcake Box"
        - paragraph: Made fresh to order
        - heading "XYZ Pineapple upside-down Cupcake Box" [level=3]
        - paragraph: A locally crafted pineapple upside-down favourite, baked fresh by Cupcakes.
        - paragraph: From ₦17,500.00
        - text: Choose
    - article:
      - link "XYZ Coconut cloud Cake Made fresh to order XYZ Coconut cloud Cake A locally crafted coconut cloud favourite, baked fresh by Celebration Cakes. From ₦16,125.00 Choose":
        - /url: /product/xyz-coconut-cloud-08
        - img "XYZ Coconut cloud Cake"
        - paragraph: Made fresh to order
        - heading "XYZ Coconut cloud Cake" [level=3]
        - paragraph: A locally crafted coconut cloud favourite, baked fresh by Celebration Cakes.
        - paragraph: From ₦16,125.00
        - text: Choose
    - article:
      - link "XYZ Mocha swirl Cake Made fresh to order XYZ Mocha swirl Cake A locally crafted mocha swirl favourite, baked fresh by Celebration Cakes. From ₦14,750.00 Choose":
        - /url: /product/xyz-mocha-swirl-07
        - img "XYZ Mocha swirl Cake"
        - paragraph: Made fresh to order
        - heading "XYZ Mocha swirl Cake" [level=3]
        - paragraph: A locally crafted mocha swirl favourite, baked fresh by Celebration Cakes.
        - paragraph: From ₦14,750.00
        - text: Choose
    - article:
      - link "XYZ Strawberry cream Cake Made fresh to order XYZ Strawberry cream Cake A locally crafted strawberry cream favourite, baked fresh by Celebration Cakes. From ₦13,375.00 Choose":
        - /url: /product/xyz-strawberry-cream-06
        - img "XYZ Strawberry cream Cake"
        - paragraph: Made fresh to order
        - heading "XYZ Strawberry cream Cake" [level=3]
        - paragraph: A locally crafted strawberry cream favourite, baked fresh by Celebration Cakes.
        - paragraph: From ₦13,375.00
        - text: Choose
    - article:
      - link "XYZ Carrot and walnut Cake Made fresh to order XYZ Carrot and walnut Cake A locally crafted carrot and walnut favourite, baked fresh by Celebration Cakes. From ₦12,000.00 Choose":
        - /url: /product/xyz-carrot-and-walnut-05
        - img "XYZ Carrot and walnut Cake"
        - paragraph: Made fresh to order
        - heading "XYZ Carrot and walnut Cake" [level=3]
        - paragraph: A locally crafted carrot and walnut favourite, baked fresh by Celebration Cakes.
        - paragraph: From ₦12,000.00
        - text: Choose
    - article:
      - link "XYZ Lemon zest Cake Customer favourite Made fresh to order XYZ Lemon zest Cake A locally crafted lemon zest favourite, baked fresh by Signature Cakes. From ₦10,625.00 Choose":
        - /url: /product/xyz-lemon-zest-04
        - img "XYZ Lemon zest Cake"
        - text: Customer favourite
        - paragraph: Made fresh to order
        - heading "XYZ Lemon zest Cake" [level=3]
        - paragraph: A locally crafted lemon zest favourite, baked fresh by Signature Cakes.
        - paragraph: From ₦10,625.00
        - text: Choose
    - article:
      - link "XYZ Red velvet Cake Customer favourite Made fresh to order XYZ Red velvet Cake A locally crafted red velvet favourite, baked fresh by Signature Cakes. From ₦9,250.00 Choose":
        - /url: /product/xyz-red-velvet-03
        - img "XYZ Red velvet Cake"
        - text: Customer favourite
        - paragraph: Made fresh to order
        - heading "XYZ Red velvet Cake" [level=3]
        - paragraph: A locally crafted red velvet favourite, baked fresh by Signature Cakes.
        - paragraph: From ₦9,250.00
        - text: Choose
    - article:
      - link "XYZ Dark chocolate Cake Customer favourite Made fresh to order XYZ Dark chocolate Cake A locally crafted dark chocolate favourite, baked fresh by Signature Cakes. From ₦7,875.00 Choose":
        - /url: /product/xyz-dark-chocolate-02
        - img "XYZ Dark chocolate Cake"
        - text: Customer favourite
        - paragraph: Made fresh to order
        - heading "XYZ Dark chocolate Cake" [level=3]
        - paragraph: A locally crafted dark chocolate favourite, baked fresh by Signature Cakes.
        - paragraph: From ₦7,875.00
        - text: Choose
    - article:
      - link "XYZ Vanilla bean Cake Customer favourite Made fresh to order XYZ Vanilla bean Cake A locally crafted vanilla bean favourite, baked fresh by Signature Cakes. From ₦6,500.00 Choose":
        - /url: /product/xyz-vanilla-bean-01
        - img "XYZ Vanilla bean Cake"
        - text: Customer favourite
        - paragraph: Made fresh to order
        - heading "XYZ Vanilla bean Cake" [level=3]
        - paragraph: A locally crafted vanilla bean favourite, baked fresh by Signature Cakes.
        - paragraph: From ₦6,500.00
        - text: Choose
- contentinfo:
  - paragraph: XYZ Cakes & Pastries
  - paragraph: Freshly made cakes and pastries for your celebrations.
  - link "hello@xyz.test":
    - /url: mailto:hello@xyz.test
  - link "+2348000000100":
    - /url: tel:+2348000000100
  - navigation "Store information":
    - link "Shop":
      - /url: /shop
    - link "Track an order":
      - /url: /track-order
    - link "FAQs":
      - /url: /faq
    - link "Contact":
      - /url: /contact
    - link "My account":
      - /url: /account
  - navigation "Social media":
    - link "Instagram":
      - /url: https://instagram.com/demo
- alert
```

# Test source

```ts
  1  | import { test, expect } from "@playwright/test";
  2  | 
  3  | const apiBase = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  4  | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  5  | 
  6  | test("XYZ and ABC local storefronts show their own distinct products and filters", async ({ request, browser }) => {
  7  |   test.setTimeout(180_000);
  8  |   const getCatalog = (host: string) => request.get(`${apiBase}/api/v1/store/products?page=1&pageSize=100`, {
  9  |     headers: { "X-Tenant-Host": host, "X-Internal-Api-Key": internalKey },
  10 |   });
  11 |   let xyzResponse;
  12 |   let abcResponse;
  13 |   try {
  14 |     [xyzResponse, abcResponse] = await Promise.all([getCatalog("xyz.localhost"), getCatalog("abc.localhost")]);
  15 |   } catch {
  16 |     test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
  17 |     return;
  18 |   }
  19 |   if (!xyzResponse.ok() || !abcResponse.ok()) {
  20 |     test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
  21 |     return;
  22 |   }
  23 | 
  24 |   const xyz = await xyzResponse.json() as { total: number; items: { name: string }[] };
  25 |   const abc = await abcResponse.json() as { total: number; items: { name: string }[] };
  26 |   expect(xyz.total).toBeGreaterThanOrEqual(24);
  27 |   expect(abc.total).toBeGreaterThanOrEqual(24);
  28 |   expect(xyz.items.map(product => product.name)).not.toEqual(abc.items.map(product => product.name));
  29 | 
  30 |   const context = await browser.newContext();
  31 |   const xyzPage = await context.newPage();
  32 |   await xyzPage.goto("http://xyz.localhost:3000/", { waitUntil: "domcontentloaded" });
> 33 |   await expect(xyzPage.getByRole("heading", { name: /All cakes and pastries from XYZ Cakes & Pastries/ })).toBeVisible();
     |                                                                                                            ^ Error: expect(locator).toBeVisible() failed
  34 |   await expect(xyzPage.getByRole("heading", { name: /XYZ / }).first()).toBeVisible();
  35 |   await expect(xyzPage.getByText("ABC Bakery & Confectionery", { exact: false })).toHaveCount(0);
  36 |   await xyzPage.goto("http://xyz.localhost:3000/shop", { waitUntil: "domcontentloaded" });
  37 |   await expect(xyzPage.getByText("Categories", { exact: true }).first()).toBeVisible();
  38 |   await expect(xyzPage.getByLabel("Minimum price")).toBeVisible();
  39 |   await xyzPage.getByLabel("From").fill("10000");
  40 |   await xyzPage.getByRole("spinbutton", { name: "To" }).fill("20000");
  41 |   await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  42 |   await expect(xyzPage).toHaveURL(/minPrice=10000/, { timeout: 45_000 });
  43 |   await expect(xyzPage.getByText(/cakes$/).first()).toBeVisible();
  44 |   const celebration = xyzPage.getByRole("checkbox", { name: "Celebration Cakes" });
  45 |   await celebration.check();
  46 |   await expect(celebration).toBeChecked();
  47 |   await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  48 |   await expect(xyzPage).toHaveURL(/categories=/, { timeout: 45_000 });
  49 | 
  50 |   const abcPage = await context.newPage();
  51 |   await abcPage.setExtraHTTPHeaders({ "x-forwarded-host": "abc.localhost" });
  52 |   // The storefront renders its content on the server. Waiting for the browser's `load`
  53 |   // event also waits for every below-the-fold product image in Next's dev server;
  54 |   // the assertions below wait for the tenant-specific SSR content we actually need.
  55 |   await abcPage.goto("http://abc.localhost:3000/", { waitUntil: "domcontentloaded" });
  56 |   await expect(abcPage.getByRole("heading", { name: /All cakes and pastries from ABC Bakery & Confectionery/ })).toBeVisible();
  57 |   await expect(abcPage.getByRole("heading", { name: /ABC / }).first()).toBeVisible();
  58 |   await expect(abcPage.getByText("XYZ Cakes & Pastries", { exact: false })).toHaveCount(0);
  59 |   await context.close();
  60 | });
  61 | 
```