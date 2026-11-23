import "./admin.css";
import { StorageCard } from "../../classroom/AdminClassroom";
import { useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { Link } from "react-router";
import { api, call } from "../../api/client";
import { Icon, type IconName } from "../../components/Icon";
import { ErrorAlert } from "../../components/ui";
import { formatDateTime } from "../../format";
import { SkeletonRows } from "../../components/Feedback";

/** Tableau de bord de l'administration : à traiter, comptes, modération, activité, EduPage. */
export function AdminDashboardPage() {
  const accounts = useQuery({ queryKey: ["admin", "stats", "accounts"], queryFn: () => call(api.GET("/api/admin/stats/accounts")) });
  const announcements = useQuery({ queryKey: ["admin", "stats", "announcements"], queryFn: () => call(api.GET("/api/admin/stats/announcements")) });
  const resources = useQuery({ queryKey: ["admin", "stats", "resources"], queryFn: () => call(api.GET("/api/admin/stats/resources")) });
  const groups = useQuery({ queryKey: ["admin", "sync", "status"], queryFn: () => call(api.GET("/api/admin/groups/sync-status")) });
  const timetable = useQuery({ queryKey: ["admin", "timetable", "status"], queryFn: () => call(api.GET("/api/admin/timetable/status")) });

  const a = accounts.data, n = announcements.data, r = resources.data;
  const toModerate = (r ? r.hidden + r.reported : 0) + (n ? n.reportedAnnouncements + n.commentsToModerate : 0);
  const lastGroups = groups.data?.lastRun;
  const tt = timetable.data;
  const syncProblem = (lastGroups && !lastGroups.succeeded) || !!tt?.rejected;

  return (
    <main className="admin-page">
      <header className="admin-head">
        <div>
          <h1>Tableau de bord</h1>
          <p className="muted">Comptes, contenus à modérer, activité et synchronisation EduPage.</p>
        </div>
        <Link className="btn btn-small" to="/annonces/nouvelle"><Icon name="plus" size={16} /> Publier une annonce</Link>
      </header>

      <section className="admin-alerts" aria-label="À traiter">
        {toModerate > 0 && (
          <AlertRow to="/admin/moderation" icon="flag" tone="warn">
            <strong>{toModerate} élément{toModerate > 1 ? "s" : ""} à modérer</strong> · ressources, annonces, commentaires
          </AlertRow>
        )}
        {a && a.unverifiedStudents > 0 && (
          <AlertRow to="/admin/comptes" icon="shield">
            <strong>{a.unverifiedStudents} étudiant{a.unverifiedStudents > 1 ? "s" : ""} non vérifié{a.unverifiedStudents > 1 ? "s" : ""}</strong> · accès limité au fil et aux ressources
          </AlertRow>
        )}
        {syncProblem && (
          <AlertRow to="/admin/synchro" icon="alert" tone="danger">
            <strong>Synchronisation EduPage à vérifier</strong> · {tt?.rejected ? "import de l'emploi du temps bloqué par le garde-fou" : "la dernière synchronisation des classes a échoué"}
          </AlertRow>
        )}
        {toModerate === 0 && !syncProblem && a?.unverifiedStudents === 0 && (
          <p className="admin-ok"><Icon name="shield" size={16} /> Rien à traiter pour l'instant.</p>
        )}
      </section>

      <div className="kpi-row">
        <Kpi label="Comptes" value={a?.total} to="/admin/comptes" />
        <Kpi label="Étudiants vérifiés" value={a?.verifiedStudents} to="/admin/comptes" />
        <Kpi label="Annonces publiées (7 j)" value={n?.publishedLast7Days} to="/admin/annonces" />
        <Kpi label="Ressources en ligne" value={r?.visible} to="/admin/ressources" />
      </div>

      <div className="admin-grid">
        <Panel title="Comptes" to="/admin/comptes" pending={accounts.isPending} error={accounts.error}>
          {a && (
            <dl className="admin-dl">
              <dt>Étudiants</dt><dd>{a.students}</dd>
              <dt>dont délégués</dt><dd>{a.delegates}</dd>
              <dt>Non vérifiés</dt><dd>{a.unverifiedStudents}</dd>
              <dt>Enseignants</dt><dd>{a.teachers}</dd>
              <dt>Administrateurs</dt><dd>{a.admins}</dd>
              <dt>Invitations en attente</dt><dd>{a.pendingInvitations}</dd>
              <dt>Suspendus</dt><dd>{a.suspended}</dd>
              <dt>Classe à rechoisir</dt><dd>{a.mustReselectGroup}</dd>
              <dt>Nouveaux comptes (7 j)</dt><dd>{a.newThisWeek}</dd>
            </dl>
          )}
        </Panel>

        <Panel title="À modérer" to="/admin/moderation" pending={resources.isPending || announcements.isPending} error={resources.error ?? announcements.error}>
          <dl className="admin-dl">
            <dt><Link to="/admin/moderation?onglet=ressources">Ressources masquées</Link></dt><dd>{r?.hidden}</dd>
            <dt><Link to="/admin/moderation?onglet=ressources">Ressources signalées</Link></dt><dd>{r?.reported}</dd>
            <dt><Link to="/admin/moderation?onglet=annonces">Annonces signalées</Link></dt><dd>{n?.reportedAnnouncements}</dd>
            <dt><Link to="/admin/moderation?onglet=commentaires">Commentaires</Link></dt><dd>{n?.commentsToModerate}</dd>
            <dt>Ressources retirées (total)</dt><dd>{r?.removed}</dd>
          </dl>
        </Panel>

        <Panel title="Activité · 7 derniers jours" to="/admin/annonces" pending={announcements.isPending || resources.isPending} error={announcements.error}>
          {n && r && (
            <dl className="admin-dl">
              <dt>Annonces de l'administration</dt><dd>{n.publishedLast7DaysByRole.Admin ?? 0}</dd>
              <dt>des enseignants</dt><dd>{n.publishedLast7DaysByRole.Enseignant ?? 0}</dd>
              <dt>des délégués</dt><dd>{n.publishedLast7DaysByRole.Delegue ?? 0}</dd>
              <dt>Commentaires</dt><dd>{n.commentsLast7Days}</dd>
              <dt>Ressources déposées</dt><dd>{r.addedLast7Days}</dd>
              <dt>Annonces en ligne / épinglées</dt><dd>{n.online} / {n.pinned}</dd>
              <dt>Téléchargements (total)</dt><dd>{r.downloads}</dd>
            </dl>
          )}
        </Panel>

        <Panel title="EduPage" to="/admin/synchro" pending={timetable.isPending || groups.isPending} error={timetable.error ?? groups.error}>
          <dl className="admin-dl">
            <dt>Classes</dt>
            <dd>{lastGroups ? <Status ok={lastGroups.succeeded}>{lastGroups.succeeded ? "À jour" : "Échec"}</Status> : "Jamais synchronisées"}</dd>
            <dt>Dernière synchro</dt><dd>{lastGroups ? formatDateTime(lastGroups.finishedAt) : "—"}</dd>
            <dt>Emploi du temps</dt>
            <dd>{tt ? <Status ok={!!tt.current && !tt.rejected}>{tt.rejected ? "Import bloqué" : tt.current ? "À jour" : "Absent"}</Status> : "—"}</dd>
            {tt?.current && <><dt>Version</dt><dd>{tt.current.label} · {tt.current.sessionCount} séances</dd></>}
            {tt?.current && <><dt>Récupéré le</dt><dd>{formatDateTime(tt.current.fetchedAt)}</dd></>}
            {tt?.current && <><dt>Semaine en cours</dt><dd>{tt.current.currentWeekParity}</dd></>}
          </dl>
        </Panel>
      </div>
      <div className="admin-storage"><StorageCard /></div>
    </main>
  );
}

function Panel({ title, to, pending, error, children }: { title: string; to: string; pending: boolean; error: unknown; children: ReactNode }) {
  return (
    <section className="admin-panel">
      <div className="admin-panel-head">
        <h2>{title}</h2>
        <Link to={to} className="admin-panel-link">Ouvrir <Icon name="arrowRight" size={14} /></Link>
      </div>
      {pending ? <SkeletonRows count={3} /> : error ? <ErrorAlert error={error} /> : children}
    </section>
  );
}

export function Kpi({ label, value, to }: { label: string; value: number | string | undefined; to?: string }) {
  const body = <><span className="kpi-value">{value ?? "—"}</span><span className="kpi-label">{label}</span></>;
  return to ? <Link className="kpi" to={to}>{body}</Link> : <div className="kpi">{body}</div>;
}

export function Status({ ok, children }: { ok: boolean; children: ReactNode }) {
  return <span className={`status-dot ${ok ? "is-ok" : "is-bad"}`}>{children}</span>;
}

function AlertRow({ to, icon, tone, children }: { to: string; icon: IconName; tone?: "warn" | "danger"; children: ReactNode }) {
  return (
    <Link to={to} className={`admin-alert${tone ? ` is-${tone}` : ""}`}>
      <Icon name={icon} size={18} /><span>{children}</span><Icon name="chevronRight" size={16} />
    </Link>
  );
}
