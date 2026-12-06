import Image from "next/image";

export function CmsRichContent({ html }: { html: string }) {
  return <div className="cms-rich-content" dangerouslySetInnerHTML={{ __html: html }} />;
}

export function CmsImage({ src, alt }: { src: string; alt: string }) {
  const url = src.startsWith("/uploads/") ? `/api/store/assets${src}` : src;
  return <Image src={url} alt={alt} width={1200} height={800} unoptimized className="h-full w-full rounded-2xl object-cover" />;
}
