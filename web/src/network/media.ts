import { useEffect } from "react";
import { api, call } from "../api/client";
import { sessionStore } from "../auth/session";

/**
 * Cookie média : les photos (/media/…) sont servies avec un cookie de 24 h, sans lien signé à chaque affichage.
 * Posé à l'ouverture de l'application, puis renouvelé toutes les 12 h et au retour sur l'onglet.
 */
let lastMediaSession = 0;
let pending: Promise<void> | null = null;

export function openMediaSession(force = false): Promise<void> {
  if (!force && Date.now() - lastMediaSession < 12 * 3_600_000) return Promise.resolve();
  if (!sessionStore.token()) return Promise.resolve();
  pending ??= (async () => {
    try {
      await call(api.POST("/api/media/session"));
      lastMediaSession = Date.now();
    } catch {
      lastMediaSession = 0;
    } finally {
      pending = null;
    }
  })();
  return pending;
}

export function useMediaSession() {
  useEffect(() => {
    void openMediaSession();
    const onVisible = () => { if (document.visibilityState === "visible") void openMediaSession(); };
    document.addEventListener("visibilitychange", onVisible);
    const timer = window.setInterval(() => void openMediaSession(), 3_600_000);
    return () => { document.removeEventListener("visibilitychange", onVisible); window.clearInterval(timer); };
  }, []);
}
