export function asset(file: string): string {
  return import.meta.env.BASE_URL + file.replace(/^\//, "");
}

export function href(path = ""): string {
  const base = import.meta.env.BASE_URL;
  const clean = path.replace(/^\//, "");
  return clean ? `${base}${clean}` : base;
}

export function isCurrent(pathname: string, path: string): boolean {
  const target = href(path).replace(/\/$/, "") || "/";
  const current = pathname.replace(/\/$/, "") || "/";
  if (path === "") return current === target;
  return current === target || current.startsWith(`${target}/`);
}
