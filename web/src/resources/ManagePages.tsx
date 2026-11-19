import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { ErrorAlert } from "../components/ui";
import { ResourceRow, VerifyGate } from "./components";
import { isForbidden, levelLabel, reasonLabel, type ReportReason } from "./resources";
import { EmptyState, SkeletonRows } from "../components/Feedback";
import { BackLink } from "../components/Social";

/** Mes dépôts : en ligne, masqués (signalements) ou retirés, avec accès à la modification. */
export function MyResourcesPage() {
  const mine = useQuery({ queryKey: ["resources", "mine"], queryFn: () => call(api.GET("/api/resources/mine")), retry: false });
  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <BackLink to="/ressources">Ressources</BackLink>
          <h1>Mes dépôts</h1>
        </div>
        <Link className="btn" to="/ressources/deposer"><Icon name="plus" size={18} /> Déposer</Link>
      </header>
      {mine.isPending ? <SkeletonRows count={3} /> : mine.isError ? (isForbidden(mine.error) ? <VerifyGate /> : <ErrorAlert error={mine.error} />) : mine.data.length === 0 ? (
        <p className="res-empty">Tu n'as encore rien déposé. Partage tes cours et tes résumés avec ta promo !</p>
      ) : (
        <div className="res-list">{mine.data.map((r) => <ResourceRow key={r.id} item={r} showSubject status />)}</div>
      )}
    </main>
  );
}

/** File de modération des ressources (onglet de /moderation) : délégué (sa filière, son niveau) ou admin (tout). */
export function ResourceModerationQueue() {
  const queue = useQuery({ queryKey: ["resources", "moderation"], queryFn: () => call(api.GET("/api/resources/moderation")), retry: false });
  return (
    <>
      <p className="muted small mod-intro">Ressources masquées automatiquement (3 signalements) ou signalées. Ouvre-les pour les retirer ou les remettre en ligne.</p>
      {queue.isPending ? <SkeletonRows count={3} /> : queue.isError ? <ErrorAlert error={queue.error} /> : queue.data.length === 0 ? (
        <EmptyState icon="check" title="Rien à modérer">Aucune ressource signalée pour l'instant.</EmptyState>
      ) : (
        <div className="res-list">
          {queue.data.map((q) => (
            <div key={q.resource.id} className="mod-item">
              <ResourceRow item={q.resource} showSubject status />
              <div className="mod-report">
                <p className="mod-reasons">
                  <strong><Icon name="flag" size={15} /> {q.reportCount} signalement{q.reportCount > 1 ? "s" : ""}</strong>
                  {Object.entries(q.reasons).map(([reason, count]) => <span key={reason} className="badge">{reasonLabel(reason as ReportReason)} · {count}</span>)}
                </p>
                <p className="muted small">Déposant : {q.realUploader} · {q.resource.program} {levelLabel(q.resource.level)}</p>
                {q.comments.length > 0 && <ul className="mod-comments">{q.comments.map((c, i) => <li key={i}>« {c} »</li>)}</ul>}
              </div>
            </div>
          ))}
        </div>
      )}
      {isForbidden(queue.error) && <p className="muted small">Réservé aux délégués et à l'administration.</p>}
    </>
  );
}
