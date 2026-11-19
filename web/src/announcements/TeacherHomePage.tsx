import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { useMe } from "../auth/useMe";
import { Icon } from "../components/Icon";
import { ErrorAlert } from "../components/ui";
import { formatLongDay } from "../timetable/timetable";
import { nowInTunis } from "../timetable/timetable";
import { typeLine } from "../resources/resources";
import { categoryLabel, formatRelative } from "./announcements";
import { AnnouncementCard } from "./components";
import { SkeletonRows } from "../components/Feedback";

/**
 * Accueil enseignant : tableau de bord. Actions principales, mes annonces (commentaires reçus),
 * mes ressources (téléchargements), puis les annonces de la fac.
 */
export function TeacherHomePage() {
  const user = useMe();
  const mine = useQuery({ queryKey: ["announcements", "mine"], queryFn: () => call(api.GET("/api/announcements/mine")) });
  const resources = useQuery({ queryKey: ["resources", "mine"], queryFn: () => call(api.GET("/api/resources/mine")) });
  const fac = useQuery({ queryKey: ["feed", "teacher"], queryFn: () => call(api.GET("/api/feed", { params: { query: { type: "Annonces" } } })) });

  const myAnnouncements = mine.data?.filter((a) => a.status === "Visible") ?? [];
  const comments = myAnnouncements.reduce((n, a) => n + a.commentCount, 0);
  const downloads = (resources.data ?? []).reduce((n, r) => n + r.downloadCount, 0);
  const others = [...(fac.data?.pinned ?? []), ...(fac.data?.items ?? []).flatMap((i) => (i.announcement ? [i.announcement] : []))]
    .filter((a) => !a.isMine).slice(0, 5);

  return (
    <main className="page page-wide page-dash">
      <header className="dash-head">
        <div>
          <p className="home-date">{formatLongDay(nowInTunis().date)}</p>
          <h1>Bonjour {user.firstName}</h1>
        </div>
        <div className="dash-actions">
          <Link className="btn" to="/annonces/nouvelle"><Icon name="plus" size={18} /> Publier une annonce</Link>
          <Link className="btn btn-secondary" to="/ressources/deposer"><Icon name="book" size={18} /> Déposer un cours</Link>
        </div>
      </header>

      <div className="dash-stats">
        <div className="dash-stat"><strong>{mine.data ? myAnnouncements.length : "—"}</strong><span>annonces en ligne</span></div>
        <div className="dash-stat"><strong>{mine.data ? comments : "—"}</strong><span>commentaires reçus</span></div>
        <div className="dash-stat"><strong>{resources.data?.length ?? "—"}</strong><span>ressources déposées</span></div>
        <div className="dash-stat"><strong>{resources.data ? downloads : "—"}</strong><span>téléchargements</span></div>
      </div>

      <div className="dash-grid">
        <section className="dash-panel">
          <div className="dash-panel-head">
            <h2>Mes annonces</h2>
            <Link to="/annonces/mes-annonces">Tout voir</Link>
          </div>
          {mine.isPending ? <SkeletonRows count={3} /> : mine.isError ? <ErrorAlert error={mine.error} /> : myAnnouncements.length === 0 ? (
            <p className="dash-empty">Pas encore d'annonce. Prévenez vos étudiants d'un examen, d'une absence ou d'un changement de salle.</p>
          ) : (
            <ul className="dash-list">
              {myAnnouncements.slice(0, 5).map((a) => (
                <li key={a.id}>
                  <Link to={`/annonces/${a.id}`}>
                    <span className="dash-item-main">
                      <strong>{a.title}</strong>
                      <span className="muted small">{categoryLabel(a.category)} · {a.targets.join(", ")} · {formatRelative(a.createdAt)}</span>
                    </span>
                    <span className="dash-item-side">
                      <span className="ann-count"><Icon name="chat" size={15} /> {a.commentCount}</span>
                      {a.lastCommentAt && <span className="muted small">dernier {formatRelative(a.lastCommentAt)}</span>}
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section className="dash-panel">
          <div className="dash-panel-head">
            <h2>Mes ressources</h2>
            <Link to="/ressources/mes-depots">Tout voir</Link>
          </div>
          {resources.isPending ? <SkeletonRows count={3} /> : resources.isError ? <ErrorAlert error={resources.error} /> : resources.data.length === 0 ? (
            <p className="dash-empty">Déposez vos supports de cours, TD et corrigés : ils apparaissent pour la filière et le niveau choisis.</p>
          ) : (
            <ul className="dash-list">
              {resources.data.slice(0, 5).map((r) => (
                <li key={r.id}>
                  <Link to={`/ressources/${r.id}`}>
                    <span className="dash-item-main">
                      <strong>{r.title}</strong>
                      <span className="muted small">{typeLine(r)} · {r.subjectName} · {r.program} {r.level}</span>
                    </span>
                    <span className="dash-item-side"><span className="ann-count"><Icon name="arrowDown" size={15} /> {r.downloadCount}</span></span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      <section className="dash-section">
        <h2 className="feed-section-title">Annonces de la fac</h2>
        {fac.isPending ? <SkeletonRows count={3} /> : fac.isError ? <ErrorAlert error={fac.error} /> : others.length === 0 ? (
          <p className="dash-empty">Aucune annonce de l'administration pour l'instant.</p>
        ) : (
          <div className="feed-list">{others.map((a) => <AnnouncementCard key={a.id} a={a} />)}</div>
        )}
      </section>
    </main>
  );
}
