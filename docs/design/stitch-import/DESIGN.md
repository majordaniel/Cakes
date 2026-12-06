---
name: Artisanal Confectionery System
colors:
  surface: '#fff8f6'
  surface-dim: '#f0d4ce'
  surface-bright: '#fff8f6'
  surface-container-lowest: '#ffffff'
  surface-container-low: '#fff0ed'
  surface-container: '#ffe9e4'
  surface-container-high: '#ffe2db'
  surface-container-highest: '#f9dcd6'
  on-surface: '#271814'
  on-surface-variant: '#574145'
  inverse-surface: '#3e2c28'
  inverse-on-surface: '#ffede9'
  outline: '#8a7175'
  outline-variant: '#ddbfc3'
  surface-tint: '#aa2f54'
  primary: '#982047'
  on-primary: '#ffffff'
  primary-container: '#b83a5e'
  on-primary-container: '#ffe2e6'
  inverse-primary: '#ffb1c0'
  secondary: '#685b5f'
  on-secondary: '#ffffff'
  secondary-container: '#f0dee3'
  on-secondary-container: '#6e6165'
  tertiary: '#6a4b00'
  on-tertiary: '#ffffff'
  tertiary-container: '#896200'
  on-tertiary-container: '#ffe6be'
  error: '#ba1a1a'
  on-error: '#ffffff'
  error-container: '#ffdad6'
  on-error-container: '#93000a'
  primary-fixed: '#ffd9df'
  primary-fixed-dim: '#ffb1c0'
  on-primary-fixed: '#3f0016'
  on-primary-fixed-variant: '#8a143d'
  secondary-fixed: '#f0dee3'
  secondary-fixed-dim: '#d3c2c7'
  on-secondary-fixed: '#22191d'
  on-secondary-fixed-variant: '#4f4448'
  tertiary-fixed: '#ffdea6'
  tertiary-fixed-dim: '#f2bf5c'
  on-tertiary-fixed: '#271900'
  on-tertiary-fixed-variant: '#5e4200'
  background: '#fff8f6'
  on-background: '#271814'
  surface-variant: '#f9dcd6'
typography:
  headline-xl:
    fontFamily: Playfair Display
    fontSize: 48px
    fontWeight: '600'
    lineHeight: 56px
  headline-xl-mobile:
    fontFamily: Playfair Display
    fontSize: 34px
    fontWeight: '600'
    lineHeight: 42px
  headline-lg:
    fontFamily: Playfair Display
    fontSize: 36px
    fontWeight: '600'
    lineHeight: 44px
  headline-lg-mobile:
    fontFamily: Playfair Display
    fontSize: 28px
    fontWeight: '600'
    lineHeight: 36px
  headline-md:
    fontFamily: Playfair Display
    fontSize: 24px
    fontWeight: '600'
    lineHeight: 32px
  headline-sm:
    fontFamily: Playfair Display
    fontSize: 20px
    fontWeight: '500'
    lineHeight: 28px
  body-lg:
    fontFamily: DM Sans
    fontSize: 18px
    fontWeight: '400'
    lineHeight: 28px
  body-md:
    fontFamily: DM Sans
    fontSize: 16px
    fontWeight: '400'
    lineHeight: 24px
  body-sm:
    fontFamily: DM Sans
    fontSize: 14px
    fontWeight: '400'
    lineHeight: 20px
  label-lg:
    fontFamily: DM Sans
    fontSize: 16px
    fontWeight: '600'
    lineHeight: 24px
    letterSpacing: 0.01em
  label-md:
    fontFamily: DM Sans
    fontSize: 14px
    fontWeight: '500'
    lineHeight: 20px
    letterSpacing: 0.02em
  label-sm:
    fontFamily: DM Sans
    fontSize: 12px
    fontWeight: '600'
    lineHeight: 16px
    letterSpacing: 0.04em
rounded:
  sm: 0.25rem
  DEFAULT: 0.5rem
  md: 0.75rem
  lg: 1rem
  xl: 1.5rem
  full: 9999px
spacing:
  gutter: 1.5rem
  gutter-mobile: 1rem
  margin: 3rem
  margin-mobile: 1.25rem
  space-xs: 0.25rem
  space-sm: 0.5rem
  space-md: 1rem
  space-lg: 1.5rem
  space-xl: 2.5rem
---

## Brand & Style
This design system embodies the warmth, sensory luxury, and celebratory craft of high-end artisanal baking in Lagos. Designed for discerning patrons ordering celebration cakes, viennoiserie, and daily gourmet bakes, the visual tone balances European pastry refinement with Lagosian warmth and festivity.

The design movement is **Warm Editorial Minimalism with Tactile Warmth**:
- Generous cream-toned negative space allowing rich food photography to lead.
- Refined serif headlines paired with precise, functional sans-serif UI.
- Restrained, intentional use of deep raspberry and celebratory gold accents to guide conversion without visual clutter.
- Soft, inviting geometry (12px standard radiuses) that evokes the tactile softness of baked goods.

## Colors
The palette creates an appetizing, welcoming ambiance anchored in natural pastry tones: butter creams, berry reductions, cocoa, and gold leaf.

- **Primary (`#B83A5E`) & Primary Dark (`#8E2543`)**: Deep raspberry provides high contrast for primary calls to action, active checkout stages, and key highlights. Hover states transition to `#8E2543`.
- **Secondary / Soft Blush (`#FBE9EE`)**: Used for soft card backgrounds, badges, and contextual highlights. Keeps contrast gentle without relying on sterile whites.
- **Tertiary / Celebratory Gold (`#C99A3B`)**: Reserved for celebratory tags (e.g., "Signature Tier", "Award Winning"), review stars, and luxury customization indicators.
- **Neutral Dark / Chocolate Brown (`#3B2A26`)**: Replaces standard black across all headings and body copy to eliminate harshness while maintaining WCAG AAA legibility.
- **Neutral Muted / Warm Taupe (`#7D6B66`)**: Handles secondary details, metadata, inactive icons, and ingredient notes.
- **Canvas / Background (`#FFF9F4`)**: Warm appetizing cream foundation that keeps photography radiant and warm.
- **Borders & Dividers (`#F2DDD8`)**: Delicate rose-cream outlines delivering structure without rigid containment.

## Typography
Typography creates an intentional balance between artisanal culinary heritage and seamless digital utility:

- **Headlines (Playfair Display)**: Display weights provide an editorial cadence, signaling bespoke craftsmanship. Never use Playfair Display below 20px or for dense product metadata.
- **Body & Product Attributes (DM Sans)**: Neutral, highly legible grotesque sans-serif ensuring product descriptions, allergy alerts, and ordering schedules remain instantly readable.
- **Labels, Pricing & Buttons (DM Sans)**: Utilizes medium and bold weights with subtle positive letter spacing to establish absolute clarity during checkout and customization workflows.

## Layout & Spacing
The layout relies on a clean, responsive 12-column grid designed for photography-driven commerce:

- **Desktop (1024px+)**: 12-column layout, `3rem` (48px) page margins, `1.5rem` (24px) gutters. Product grids display in 3 or 4 columns.
- **Tablet (768px - 1023px)**: 8-column layout, `2rem` (32px) margins, `1.25rem` (20px) gutters. Product cards display in 2 columns.
- **Mobile (< 768px)**: 4-column layout, `1.25rem` (20px) margins, `1rem` (16px) gutters. Single or double-card presentation with horizontal swipe rails for seasonal collections.

Spacing focuses on rhythmic product separation: `space-md` between form fields and product labels, `space-lg` between visual card sections, and `space-xl` separating promotional blocks.

## Elevation & Depth
Depth mimics physical light falling across soft surfaces, strictly avoiding heavy synthetic drop shadows.

- **Resting Surface Elevation**: Cards and floating controls use ambient shadows tinted with neutral chocolate brown: `0 4px 20px -2px rgba(59, 42, 38, 0.06)`.
- **Interactive / Hover Elevation**: Product cards on hover and open dropdowns lift slightly: `0 12px 28px -4px rgba(59, 42, 38, 0.12)`.
- **Overlays & Drawers**: Modals, quick-view panes, and slide-in carts use `0 24px 48px -8px rgba(59, 42, 38, 0.18)` over a blurred backdrop of `#3B2A26` at 30% opacity.
- **Structural Outlines**: When elevation is zero (e.g., flat inputs, table rows), delineate surfaces with a subtle 1px border using `#F2DDD8`.

## Shapes
A unified radius of 12px (`0.75rem` / standard rounded token level 2) is applied across all primary interactive surfaces, product imagery, text fields, and structural containers.

- Standard cards, containers, and interactive inputs: `12px`.
- Large banner cards and sheet overlays: `rounded-lg` (16px / `1rem`).
- Pills, category tags, and counters: Fully rounded pill shape for quick tactile selection.

## Components

### Buttons
- **Primary**: Background `#B83A5E`, text `#FFF9F4`, 12px radius, font `label-md`. Hover shifts background to `#8E2543` with elevated shadow. Focus ring: 2px offset `#B83A5E`.
- **Secondary**: Background `#FBE9EE`, text `#B83A5E`, 12px radius, no border. Hover shifts background to `#F2DDD8`.
- **Outline / Filter**: Background transparent, 1px border `#F2DDD8`, text `#3B2A26`. Hover state shifts border to `#B83A5E` and text to `#B83A5E`.

### Cards (Product & Category)
- Background `#FFFFFF` or `#FFF9F4` with a 1px border in `#F2DDD8`.
- Image aspect ratio: 1:1 for bakery catalog items; 4:5 for multi-tier celebration cakes.
- Resting shadow: `0 4px 20px -2px rgba(59, 42, 38, 0.06)`. Smooth transition to hover shadow `0 12px 28px -4px rgba(59, 42, 38, 0.12)`.
- Internal padding: `space-md` (16px).

### Input Fields & Selectors
- Default: Height 48px, background `#FFFFFF`, 12px radius, 1px border in `#F2DDD8`, text `#3B2A26`, placeholder `#7D6B66`.
- Active / Focus: Border changes to `#B83A5E` with a 2px soft halo (`rgba(184, 58, 94, 0.15)`).
- Date & Pickup Time Selector: Custom dropdown with secondary blush fill `#FBE9EE` on calendar highlights.

### Chips & Flavor Selectors
- Unselected: Height 36px, background `#FFF9F4`, border 1px solid `#F2DDD8`, text `#3B2A26`.
- Selected: Background `#FBE9EE`, border 1.5px solid `#B83A5E`, text `#B83A5E`.

### Checkboxes & Radios
- Size 20x20px with 4px border radius for checkboxes and circular radius for radios.
- Unchecked: 1.5px border `#7D6B66`, background `#FFFFFF`.
- Checked: Background `#B83A5E`, border `#B83A5E`, checkmark glyph in `#FFF9F4`.

### Bespoke Cake Tier / Add-on Stepper
- Increment and decrement controls styled as 36px circular or 12px rounded squares using `#FBE9EE` with deep raspberry `#B83A5E` glyphs.