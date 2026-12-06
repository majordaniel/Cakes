export type CmsBanner = { id: string; title: string; subtitle: string | null; imageUrl: string; linkUrl: string | null; position: string; sortOrder: number; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null };
export type CmsPage = { id: string; title: string; slug: string; summary: string | null; bodyHtml: string; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null; seoTitle: string | null; seoDescription: string | null };
export type CmsFaq = { id: string; question: string; answerHtml: string; sortOrder: number; isPublished: boolean };
export type CmsBlogPost = { id: string; title: string; slug: string; summary: string | null; bodyHtml: string; coverImageUrl: string | null; authorName: string | null; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null; seoTitle: string | null; seoDescription: string | null };
export type CmsMenuItem = { id?: string; parentItemId: string | null; label: string; url: string; isExternal: boolean; sortOrder: number };
export type CmsMenu = { id: string; name: string; location: "Header" | "Footer"; items: CmsMenuItem[] };
export type CmsFeaturedItem = { id?: string; kind: "Product" | "Category"; targetId: string; label: string | null; sortOrder: number; isActive: boolean; startsAtUtc: string | null; endsAtUtc: string | null; name?: string; slug?: string; imageUrl?: string | null; price?: number | null };
export type CmsSettings = { contactEmail: string | null; contactPhone: string | null; contactAddress: string | null; socialLinks: { label: string; url: string }[] };

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/auth/admin/v1/admin/cms${path}`, {
    ...init, cache: "no-store",
    headers: { ...(init?.body instanceof FormData ? {} : { "content-type": "application/json" }), ...init?.headers },
  });
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { message?: string; code?: string; title?: string } | null;
    throw new Error(body?.message ?? body?.title ?? `CMS request failed (${response.status})`);
  }
  return (response.status === 204 ? undefined : response.json()) as Promise<T>;
}
const json = (method: string, body: unknown): RequestInit => ({ method, body: JSON.stringify(body) });

export const adminCmsApi = {
  banners: () => request<CmsBanner[]>("/banners"), saveBanner: (id: string | null, body: Omit<CmsBanner, "id">) => request<CmsBanner>(id ? `/banners/${id}` : "/banners", json(id ? "PUT" : "POST", body)), deleteBanner: (id: string) => request<void>(`/banners/${id}`, { method: "DELETE" }),
  pages: () => request<CmsPage[]>("/pages"), savePage: (id: string | null, body: Omit<CmsPage, "id">) => request<CmsPage>(id ? `/pages/${id}` : "/pages", json(id ? "PUT" : "POST", body)), deletePage: (id: string) => request<void>(`/pages/${id}`, { method: "DELETE" }),
  faqs: () => request<CmsFaq[]>("/faqs"), saveFaq: (id: string | null, body: Omit<CmsFaq, "id">) => request<CmsFaq>(id ? `/faqs/${id}` : "/faqs", json(id ? "PUT" : "POST", body)), deleteFaq: (id: string) => request<void>(`/faqs/${id}`, { method: "DELETE" }),
  posts: () => request<CmsBlogPost[]>("/blog"), savePost: (id: string | null, body: Omit<CmsBlogPost, "id">) => request<CmsBlogPost>(id ? `/blog/${id}` : "/blog", json(id ? "PUT" : "POST", body)), deletePost: (id: string) => request<void>(`/blog/${id}`, { method: "DELETE" }),
  menus: () => request<CmsMenu[]>("/menus"), saveMenu: (id: string | null, body: { name: string; location: "Header" | "Footer"; items: CmsMenuItem[] }) => request<CmsMenu>(id ? `/menus/${id}` : "/menus", json(id ? "PUT" : "POST", body)), deleteMenu: (id: string) => request<void>(`/menus/${id}`, { method: "DELETE" }),
  featured: () => request<CmsFeaturedItem[]>("/featured"), saveFeatured: (items: CmsFeaturedItem[]) => request<void>("/featured", json("PUT", items)),
  settings: () => request<CmsSettings>("/site-settings"), saveSettings: (body: CmsSettings) => request<CmsSettings>("/site-settings", json("PUT", body)),
  uploadImage: (file: File) => { const data = new FormData(); data.append("file", file); return request<{ storageKey: string; thumbUrl: string; mediumUrl: string; largeUrl: string }>("/images", { method: "POST", body: data }); },
};
