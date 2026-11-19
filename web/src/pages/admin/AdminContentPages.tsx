import "./admin.css";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Link } from "react-router";
import { api, call, type Schemas } from "../../api/client";
import { categoryLabel, CATEGORIES, roleBadge, type AnnouncementCategory } from "../../announcements/announcements";
import { Icon } from "../../components/Icon";
import { Button, ErrorAlert } from "../../components/ui";
import { formatDate, formatDateTime } from "../../format";
import { levelLabel, typeLabel } from "../../resources/resources";
import { Kpi } from "./AdminDashboardPage";
import { SkeletonRows } from "../../components/Feedback";

type Status = Schemas["AnnouncementStatus"];

/** Toutes les annonces de la plateforme : filtres, recherche, accès au détail (modération, retrait). */
export function AdminAnnouncementsPage() {
  const [text, setText] = useState("");
  const [q, setQ] = useState("");
  const [status, setStatus] = useState<Status | "">("");
  const [category, setCategory] = useState<AnnouncementCategory | "">("");
  const [expired, setExpired] = useState<"" | "true" | "false">("");
  const [page, setPage] = useState(1);
  useEffect(() => { const t = setTimeout(() => { setQ(text.trim()); setPage(1); }, 300); return () => clearTimeout(t); }, [text]);

  const list = useQuery({
    queryKey: ["admin", "announcements", q, status, category, expired, page],
    queryFn: () => call(api.GET("/api/admin/announcements", { params: { query: {
      q: q || undefined, status: status || undefined, category: category || undefined,
      expired: expired === "" ? undefined : expired === "true", page,
    } } })),
    placeholderData: keepPreviousData,
  });
  const data = list.data;
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Annonces</h1>
          <p className="muted">Toutes les annonces publiées sur myFsm. Ouvre une annonce pour la retirer ou classer ses signalements.</p>
        </div>
        <Link className="btn btn-small" to="/annonces/nouvelle"><Icon name="plus" size={16} /> Publier une annonce</Link>
      </header>

      <div className="admin-filters">
        <input type="search" placeholder="Titre ou auteur…" aria-label="Rechercher" value={text} onChange={(e) => setText(e.target.value)} />
        <select aria-label="Statut" value={status} onChange={(e) => { setStatus(e.target.value as Status | ""); setPage(1); }}>
          <option value="">Tous les statuts</option>
          <option value="Visible">En ligne</option>
          <option value="Retiree">Retirées</option>
        </select>
        <select aria-label="Catégorie" value={category} onChange={(e) => { setCategory(e.target.value as AnnouncementCategory | ""); setPage(1); }}>
          <option value="">Toutes les catégories</option>
          {CATEGORIES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
        <select aria-label="Expiration" value={expired} onChange={(e) => { setExpired(e.target.value as "" | "true" | "false"); setPage(1); }}>
          <option value="">En cours et expirées</option>
          <option value="false">En cours</option>
          <option value="true">Expirées</option>
        </select>
      </div>

      {list.isPending ? <SkeletonRows count={3} /> : list.isError ? <ErrorAlert error={list.error} /> : (
        <>
          <div className="table-wrap">
            <table className="admin-table">
              <thead>
                <tr><th>Annonce</th><th>Auteur</th><th>Cibles</th><th>Publiée</th><th className="num">Commentaires</th><th>État</th></tr>
              </thead>
              <tbody>
                {data!.items.length === 0 && <tr><td colSpan={6} className="muted">Aucune annonce.</td></tr>}
                {data!.items.map((a) => (
                  <tr key={a.id}>
                    <td>
                      <Link className="cell-title" to={`/annonces/${a.id}`}>{a.title}</Link>
                      <span className="cell-sub">{categoryLabel(a.category)}</span>
                    </td>
                    <td>{a.authorName}<span className="cell-sub">{roleBadge(a.authorRole)}</span></td>
                    <td>{a.targets.join(", ")}</td>
                    <td>{formatDate(a.createdAt)}{a.editedAt && <span className="cell-sub">modifiée</span>}</td>
                    <td className="num">{a.commentCount}</td>
                    <td>
                      <span className="badges">
                        {a.status === "Retiree" ? <span className="tag is-bad">Retirée</span> : a.isExpired ? <span className="tag">Expirée</span> : <span className="tag">En ligne</span>}
                        {a.isPinned && <span className="tag">Épinglée</span>}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="pager">
            <span>{data!.total} annonce{data!.total > 1 ? "s" : ""}</span>
            <span className="actions">
              <Button variant="secondary" size="small" disabled={page <= 1} onClick={() => setPage(page - 1)}>Précédentes</Button>
              <span>{page} / {pages}</span>
              <Button variant="secondary" size="small" disabled={page >= pages} onClick={() => setPage(page + 1)}>Suivantes</Button>
            </span>
          </div>
        </>
      )}
    </main>
  );
}

/** Ressources vues par l'administration : chiffres, répartition par filière, les plus téléchargées. */
export function AdminResourcesPage() {
  const stats = useQuery({ queryKey: ["admin", "stats", "resources"], queryFn: () => call(api.GET("/api/admin/stats/resources")) });
  const s = stats.data;
  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Ressources</h1>
          <p className="muted">Ce que les étudiants et les enseignants partagent, par filière et par niveau.</p>
        </div>
        <Link className="btn btn-secondary btn-small" to="/admin/moderation?onglet=ressources">Modération</Link>
      </header>
      {stats.isPending ? <SkeletonRows count={3} /> : stats.isError ? <ErrorAlert error={stats.error} /> : (
        <>
          <div className="kpi-row">
            <Kpi label="En ligne" value={s!.visible} />
            <Kpi label="Déposées (7 j)" value={s!.addedLast7Days} />
            <Kpi label="À modérer" value={s!.hidden + s!.reported} to="/admin/moderation?onglet=ressources" />
            <Kpi label="Téléchargements" value={s!.downloads} />
          </div>
          <div className="admin-grid">
            <section className="admin-panel">
              <div className="admin-panel-head"><h2>Par filière et niveau</h2></div>
              {s!.byProgram.length === 0 ? <p className="muted small">Aucune ressource en ligne.</p> : (
                <div className="table-wrap">
                  <table className="admin-table">
                    <thead><tr><th>Filière</th><th className="num">Ressources</th><th className="num">7 j</th><th className="num">Matières</th></tr></thead>
                    <tbody>
                      {s!.byProgram.map((p) => (
                        <tr key={`${p.program}-${p.level}`}>
                          <td><Link to={`/ressources?filiere=${p.program}&niveau=${p.level}`}>{p.program} · {levelLabel(p.level)}</Link></td>
                          <td className="num">{p.visible}</td><td className="num">{p.addedLast7Days}</td><td className="num">{p.subjects}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
            <section className="admin-panel">
              <div className="admin-panel-head"><h2>Les plus téléchargées</h2></div>
              {s!.mostDownloaded.length === 0 ? <p className="muted small">Aucun téléchargement pour l'instant.</p> : (
                <div className="table-wrap">
                  <table className="admin-table">
                    <thead><tr><th>Ressource</th><th className="num">Téléch.</th></tr></thead>
                    <tbody>
                      {s!.mostDownloaded.map((r) => (
                        <tr key={r.id}>
                          <td><Link className="cell-title" to={`/ressources/${r.id}`}>{r.title}</Link>
                            <span className="cell-sub">{typeLabel(r.type)} · {r.subjectName} · {r.program} {r.level} · {formatDateTime(r.createdAt)}</span></td>
                          <td className="num">{r.downloadCount}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          </div>
        </>
      )}
    </main>
  );
}
