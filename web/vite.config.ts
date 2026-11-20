import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { VitePWA } from "vite-plugin-pwa";

// En dev (npm run dev), /api est relayé vers l'API : même origine, le cookie de refresh fonctionne.
const apiTarget = process.env.API_URL ?? "http://localhost:8080";

export default defineConfig({
  plugins: [
    react(),
    VitePWA({
      registerType: "autoUpdate",
      // Enregistrement fait dans src/pwa.ts (vérification régulière des mises à jour, rechargement automatique).
      injectRegister: false,
      includeAssets: ["icon.svg", "apple-touch-icon.png"],
      manifest: {
        name: "myFsm",
        short_name: "myFsm",
        description: "L'espace des étudiants de la Faculté des Sciences de Monastir.",
        lang: "fr",
        start_url: "/",
        scope: "/",
        display: "standalone",
        background_color: "#f6f6fb",
        theme_color: "#5b4cf0",
        icons: [
          { src: "/pwa-192.png", sizes: "192x192", type: "image/png" },
          { src: "/pwa-512.png", sizes: "512x512", type: "image/png" },
          { src: "/pwa-512-maskable.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
        ],
      },
      workbox: {
        // L'API n'est jamais mise en cache : seules les ressources de l'application le sont.
        navigateFallback: "/index.html",
        // Nouvelle version : elle prend la main tout de suite (pas d'attente de fermeture des onglets).
        skipWaiting: true,
        clientsClaim: true,
        cleanupOutdatedCaches: true,
        navigateFallbackDenylist: [/^\/api\//, /^\/health/, /^\/openapi\//, /^\/swagger/],
        globPatterns: ["**/*.{js,css,html,svg,png,woff2}"],
      },
    }),
  ],
  server: {
    port: 3000,
    proxy: { "/api": { target: apiTarget, changeOrigin: false } },
  },
  preview: { port: 3000, proxy: { "/api": { target: apiTarget } } },
});
