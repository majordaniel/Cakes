import type { CSSProperties } from "react";
import type { StoreConfig } from "@/lib/tenant/config";

export function themeVariables(config: StoreConfig | null): CSSProperties {
  const primary = config?.theme.primaryColor ?? "var(--brand-primary-default)";
  const secondary = config?.theme.secondaryColor ?? "var(--brand-secondary-default)";
  return {
    "--brand-primary": primary,
    "--brand-secondary": secondary,
    "--primary": primary,
    "--secondary": secondary,
    "--ring": primary,
    "--font-store-heading": config?.theme.headingFont ? `"${config.theme.headingFont}", var(--font-playfair-display), serif` : "var(--font-playfair-display), Georgia, serif",
    "--font-store-body": config?.theme.bodyFont ? `"${config.theme.bodyFont}", var(--font-geist-sans)` : "var(--font-geist-sans)",
  } as CSSProperties;
}
