import type { Lang } from "../data/content";

export function asset(file: string): string {
  return import.meta.env.BASE_URL + file.replace(/^\//, "");
}

export function homeHref(lang: Lang): string {
  const base = import.meta.env.BASE_URL;
  return lang === "ru" ? `${base}ru/` : base;
}

export function systemHref(lang: Lang, slug: string): string {
  const base = import.meta.env.BASE_URL;
  return lang === "ru" ? `${base}ru/systems/${slug}/` : `${base}systems/${slug}/`;
}

export function switchLang(pathname: string, lang: Lang): string {
  const base = import.meta.env.BASE_URL;
  const rest = pathname.startsWith(base) ? pathname.slice(base.length) : pathname.replace(/^\//, "");
  if (lang === "en") return `${base}ru/${rest}`;
  return `${base}${rest.replace(/^ru\//, "")}`;
}

export function absolute(pathname: string): string {
  return new URL(pathname, import.meta.env.SITE).href;
}
