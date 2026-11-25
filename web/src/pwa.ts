import { registerSW } from "virtual:pwa-register";

/**
 * Mises à jour de l'application installée (service worker) :
 * - vérifie s'il y a une nouvelle version au chargement, au retour sur l'onglet et toutes les minutes ;
 * - dès que la nouvelle version a pris la main, la page se recharge d'elle-même (pas besoin de Ctrl+Maj+R).
 */
if ("serviceWorker" in navigator) {
  registerSW({
    immediate: true,
    onRegisteredSW(_url, registration) {
      if (!registration) return;
      const check = () => { if (navigator.onLine) void registration.update().catch(() => undefined); };
      check();
      setInterval(check, 60_000);
      document.addEventListener("visibilitychange", () => { if (document.visibilityState === "visible") check(); });
    },
  });

  // La nouvelle version contrôle la page : on recharge une seule fois pour l'afficher.
  // (Première visite : aucune version précédente, rien à recharger.)
  const hadController = !!navigator.serviceWorker.controller;
  let reloading = false;
  navigator.serviceWorker.addEventListener("controllerchange", () => {
    if (reloading || !hadController) return;
    reloading = true;
    window.location.reload();
  });
}

/**
 * Installation de l'application (PWA) : le navigateur propose l'installation très tôt (« beforeinstallprompt »),
 * souvent avant que la page d'accueil ne s'affiche ; on garde la proposition pour le bouton « Installer ».
 */
type InstallPromptEvent = Event & { prompt: () => Promise<void>; userChoice: Promise<{ outcome: "accepted" | "dismissed" }> };
let deferredInstall: InstallPromptEvent | null = null;
const installListeners = new Set<() => void>();
const notifyInstall = () => installListeners.forEach((l) => l());

window.addEventListener("beforeinstallprompt", (e) => {
  e.preventDefault(); // pas de bandeau automatique : l'installation se fait depuis le bouton
  deferredInstall = e as InstallPromptEvent;
  notifyInstall();
});
window.addEventListener("appinstalled", () => {
  deferredInstall = null;
  notifyInstall();
});

export const installPrompt = {
  available: () => deferredInstall !== null,
  subscribe: (listener: () => void) => {
    installListeners.add(listener);
    return () => installListeners.delete(listener);
  },
  /** Ouvre la fenêtre d'installation du navigateur ; true si l'utilisateur a accepté. */
  async open(): Promise<boolean> {
    const event = deferredInstall;
    if (!event) return false;
    deferredInstall = null;
    notifyInstall();
    await event.prompt();
    return (await event.userChoice).outcome === "accepted";
  },
};

export const isIos = () => /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
export const isStandalone = () => window.matchMedia("(display-mode: standalone)").matches || (navigator as Navigator & { standalone?: boolean }).standalone === true;
