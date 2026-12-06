import type { ReactNode } from "react";
import { Suspense } from "react";
import Image from "next/image";
import Link from "next/link";
import { loadStoreConfig } from "@/lib/tenant/config";
import { themeVariables } from "@/lib/tenant/theme";
import { StoreLoading } from "@/components/storefront/storefront-states";
import { CartIndicator } from "@/components/storefront/cart-indicator";
import { CustomerUserMenu } from "@/components/storefront/customer-user-menu";
import { storefrontApi, type CmsPublicMenuItem } from "@/lib/api/storefront";

export default function StorefrontLayout({ children }: { children: ReactNode }) {
  return <Suspense fallback={<StorefrontFallback />}><TenantStorefrontLayout>{children}</TenantStorefrontLayout></Suspense>;
}

async function TenantStorefrontLayout({ children }: { children: ReactNode }) {
  const [config, cms] = await Promise.all([loadStoreConfig(), storefrontApi.cmsHome().catch(() => null)]);
  const headerLinks = cms?.headerMenu ?? [];
  const footerLinks = cms?.footerMenu ?? [];
  return (
    <div className="min-h-screen bg-background text-foreground" style={themeVariables(config)}>
      <header className="storefront-header sticky top-0 z-40 border-b border-border bg-card/95 backdrop-blur-xl">
        <div className="mx-auto flex min-h-[4.5rem] max-w-[1440px] items-center justify-between gap-4 px-5 sm:px-8">
          <Link href="/" aria-label={`${config?.tenantName ?? "CakeShop"} home`} className="flex min-w-0 items-center gap-3 font-semibold tracking-tight">
            {config?.theme.logoUrl
            ? <Image src={config.theme.logoUrl.startsWith("/uploads/") ? `/api/store/assets${config.theme.logoUrl}` : config.theme.logoUrl} alt={config.tenantName} width={148} height={40} unoptimized className="h-9 w-auto object-contain" />
            : <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-secondary font-serif text-lg text-primary" aria-hidden="true">{(config?.tenantName ?? "C").slice(0, 1).toUpperCase()}</span>}
            <span className="hidden max-w-[14rem] truncate font-serif text-lg sm:inline">{config?.tenantName ?? "CakeShop"}</span>
          </Link>
          <nav className="flex items-center gap-2 sm:gap-5" aria-label="Storefront">
            <Link href="/shop" className="hidden min-h-11 items-center rounded-xl px-3 text-sm font-medium hover:bg-secondary sm:inline-flex">Shop all</Link>
            {headerLinks.slice(0, 4).map(item => <CmsNavLink key={item.id} item={item} />)}
            <Link href="/account" className="hidden min-h-11 items-center rounded-xl px-3 text-sm font-medium hover:bg-secondary sm:inline-flex">My orders</Link>
            <CartIndicator /><CustomerUserMenu />
          </nav>
        </div>
        <div className="border-t border-border/70 bg-secondary/45"><div className="mx-auto flex max-w-[1440px] items-center justify-between px-5 py-2 text-xs text-muted-foreground sm:px-8"><span>Made to order, finished with care</span><span>Pickup and local delivery available</span></div></div>
      </header>
      <div className="min-h-[calc(100vh-7rem)]">{children}</div>
      <footer className="mt-12 border-t border-border bg-secondary/45"><div className="mx-auto flex max-w-[1440px] flex-col gap-5 px-5 py-7 sm:flex-row sm:items-start sm:justify-between sm:px-8"><div><p className="font-serif text-lg font-semibold">{config?.tenantName ?? "CakeShop"}</p><p className="mt-1 text-xs text-muted-foreground">Freshly made cakes and pastries for your celebrations.</p>{cms?.siteSettings.contactEmail && <a className="mt-2 block text-xs text-muted-foreground hover:text-primary" href={`mailto:${cms.siteSettings.contactEmail}`}>{cms.siteSettings.contactEmail}</a>}{cms?.siteSettings.contactPhone && <a className="mt-1 block text-xs text-muted-foreground hover:text-primary" href={`tel:${cms.siteSettings.contactPhone}`}>{cms.siteSettings.contactPhone}</a>}</div><nav aria-label="Store information" className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted-foreground"><Link href="/shop" className="hover:text-primary">Shop</Link><Link href="/track-order" className="hover:text-primary">Track an order</Link><Link href="/faq" className="hover:text-primary">FAQs</Link><Link href="/contact" className="hover:text-primary">Contact</Link><Link href="/account" className="hover:text-primary">My account</Link>{footerLinks.map(item => <CmsNavLink key={item.id} item={item} />)}</nav>{cms?.siteSettings.socialLinks.length ? <nav aria-label="Social media" className="flex flex-wrap gap-3 text-xs">{cms.siteSettings.socialLinks.map(link => <a key={link.url} href={link.url} target="_blank" rel="noreferrer" className="font-semibold text-primary hover:underline">{link.label}</a>)}</nav> : null}</div></footer>
    </div>
  );
}

function CmsNavLink({ item }: { item: CmsPublicMenuItem }) {
  const safeExternal = item.isExternal && /^https:\/\//i.test(item.url);
  return <Link href={safeExternal ? item.url : item.url.startsWith("/") ? item.url : `/${item.url}`} target={safeExternal ? "_blank" : undefined} rel={safeExternal ? "noreferrer" : undefined} className="inline-flex min-h-11 items-center rounded-xl px-3 text-sm font-medium hover:bg-secondary">{item.label}</Link>;
}

function StorefrontFallback() {
  return <div className="min-h-screen bg-background text-foreground"><header className="border-b bg-card"><div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-5"><Link href="/" className="font-serif text-lg font-semibold">CakeShop</Link><nav className="flex items-center gap-3 text-sm"><Link href="/shop">Shop</Link><CartIndicator /><Link href="/login">Sign in</Link></nav></div></header><StoreLoading label="Preparing your storefront…" /></div>;
}
