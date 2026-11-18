import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { ErrorAlert, Loading } from "../components/ui";
import { ResourceRow, VerifyGate } from "./components";
import { isForbidden, levelLabel, reasonLabel, type ReportReason } from "./resources";

/** Mes dépôts : en ligne, masqués (signalements) ou retirés, avec accès à la modification. */
export function MyResourcesPage() {
  const mine = useQuery({ queryKey: ["resources", "mine"], queryFn: () => call(api.GET("/api/resources/mine")), retry: false });
  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <p className="home-date"><Link to="/ressources">Ressources</Link></p>
          <h1>Mes dépôts</h1>
        </div>
        <Link className="btn" to="/ressources/deposer"><Icon name="plus" size={18} /> Déposer</Link>
      </header>
      {mine.isPending ? <Loading /> : mine.isError ? (isForbidden(mine.error) ? <VerifyGate /> : <ErrorAlert error={mine.error} />) : mine.data.length === 0 ? (
        <p className="res-empty">Tu n'as encore rien déposé. Partage tes cours et tes résumés avec ta promo !</p>
      ) : (
        <div className="res-list">{mine.data.map((r) => <ResourceRow key={r.id} item={r} showSubject status />)}</div>
      )}
    </main>
  );
}

/** File de modération : délégué (sa filière, son niveau) ou admin (tout). */
export function ModerationPage() {
  const queue = useQuery({ queryKey: ["resources", "moderation"], queryFn: () => call(api.GET("/api/resources/moderation")), retry: false });
  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <p className="home-date"><Link to="/ressources">Ressources</Link></p>
          <h1>Modération</h1>
          <p className="muted">Ressources masquées automatiquement (3 signalements) ou signalées. Ouvre-les pour les retirer ou les remettre en ligne.</p>
        </div>
      </header>
      {queue.isPending ? <Loading /> : queue.isError ? <ErrorAlert error={queue.error} /> : queue.data.length === 0 ? (
        <p className="res-empty">Rien à modérer pour l'instant.</p>
      ) : (
        <div className="res-list">
          {queue.data.map((q) => (
            <div key={q.resource.id} className="mod-item">
              <ResourceRow item={q.resource} showSubject status />
              <p className="mod-reasons">
                <strong>{q.reportCount} signalement{q.reportCount > 1 ? "s" : ""}</strong>
                {Object.entries(q.reasons).map(([reason, count]) => <span key={reason}>{reasonLabel(reason as ReportReason)} ({count})</span>)}
                <span className="muted">Déposant : {q.realUploader} · {q.resource.program} {levelLabel(q.resource.level)}</span>
              </p>
              {q.comments.length > 0 && <ul className="mod-comments">{q.comments.map((c, i) => <li key={i}>« {c} »</li>)}</ul>}
            </div>
          ))}
        </div>
      )}
      {isForbidden(queue.error) && <p className="muted small">Réservé aux délégués et à l'administration.</p>}
    </main>
  );
}
