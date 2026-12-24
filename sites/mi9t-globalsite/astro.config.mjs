import { defineConfig } from "astro/config";
import tailwindcss from "@tailwindcss/vite";

// GitHub Pages serves this project site under /mi9t-globalsite.
// SITE_BASE=/ is only for a local preview at the server root.
const base = process.env.SITE_BASE ?? "/mi9t-globalsite";

export default defineConfig({
  site: "https://flinchiks6.github.io",
  base,
  output: "static",
  trailingSlash: "always",
  build: {
    format: "directory"
  },
  server: {
    host: "0.0.0.0",
    port: 4321,
    allowedHosts: true
  },
  vite: {
    plugins: [tailwindcss()],
    server: {
      host: "0.0.0.0",
      allowedHosts: true
    }
  }
});
