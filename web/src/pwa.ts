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
