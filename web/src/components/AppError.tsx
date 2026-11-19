import { useState } from "react";
import { Link, useRouteError } from "react-router";

/**
 * Récupère la dernière version du site : désinstalle l'application en cache (service worker),
 * vide ses caches puis recharge. Corrige le cas d'une ancienne version encore en mémoire après une mise à jour.
 */
export async function reloadLatestVersion() {
  try {
    const regs = (await navigator.serviceWorker?.getRegistrations()) ?? [];
    await Promise.all(regs.map((r) => r.unregister()));
    if ("caches" in window) await Promise.all((await caches.keys()).map((k) => caches.delete(k)));
  } catch { /* on recharge quand même */ }
  location.reload();
}

/** Page affichée quand une page plante : message clair plutôt qu'une erreur technique. */
export function AppError() {
  const error = useRouteError();
  const [busy, setBusy] = useState(false);
  if (import.meta.env.DEV) console.error(error);
  return (
    <div className="card">
      <h1>Cette page n'a pas pu s'afficher</h1>
      <p className="muted">
        Le site vient peut-être d'être mis à jour. Recharge pour obtenir la dernière version ; si le problème
        continue, reviens à l'accueil.
      </p>
      <div className="actions">
        <button className="btn" disabled={busy} onClick={() => { setBusy(true); void reloadLatestVersion(); }}>
          {busy ? "Rechargement…" : "Recharger"}
        </button>
        <Link className="btn btn-secondary" to="/" reloadDocument>Retour à l'accueil</Link>
      </div>
    </div>
  );
}
