import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { ApiError } from "../../api/errors";
import { Alert, Button, ErrorAlert, PageHeader } from "../../components/ui";
import { formatDateTime } from "../../format";
import { AdminTimetableCard } from "./AdminTimetableCard";
import { confirmAction, SkeletonRows } from "../../components/Feedback";

type Run = Schemas["GroupImportResult"];

export function AdminSyncPage() {
  const queryClient = useQueryClient();
  const status = useQuery({ queryKey: ["admin", "sync", "status"], queryFn: () => call(api.GET("/api/admin/groups/sync-status")) });
  const runs = useQuery({
    queryKey: ["admin", "sync", "runs"],
    queryFn: () => call(api.GET("/api/admin/groups/sync-runs", { params: { query: { limit: 20 } } })),
  });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ["admin", "sync"] });
    void queryClient.invalidateQueries({ queryKey: ["groups", "tree"] });
    void queryClient.invalidateQueries({ queryKey: ["admin", "users"] });
    void queryClient.invalidateQueries({ queryKey: ["admin", "timetable"] });
    void queryClient.invalidateQueries({ queryKey: ["timetable"] });
  };

  const sync = useMutation({
    mutationFn: () => call(api.POST("/api/admin/edupage/sync")),
    onSettled: refresh,
  });

  const newYear = useMutation({
    mutationFn: () => call(api.POST("/api/admin/academic-year/reset-groups")),
    onSuccess: refresh,
  });

  const syncError = sync.error instanceof ApiError ? sync.error : null;

  return (
    <main className="page">
      <PageHeader title="Synchronisation des classes">
        Les classes et l'emploi du temps sont récupérés sur EduPage, chaque nuit et à la demande.
      </PageHeader>

      <div className="stack">
        <section className="card">
          <div className="card-title">
            <h2>Synchroniser maintenant</h2>
            <Button loading={sync.isPending} onClick={() => sync.mutate()}>
              {sync.isPending ? "Synchronisation… (jusqu'à 1 min)" : "Synchroniser depuis EduPage"}
            </Button>
          </div>
          {sync.isSuccess && (
            <>
              <Alert kind="success">Synchronisation réussie.</Alert>
              <RunDetails run={sync.data} />
            </>
          )}
          {syncError && (
            <Alert kind="error">
              {syncError.code === "sync_guard_triggered" && <strong>Garde-fou déclenché : aucune modification. </strong>}
              {syncError.code === "edupage_unavailable" && <strong>EduPage injoignable ou trop lent : aucune modification. </strong>}
              {syncError.code === "sync_in_progress" && <strong>Une synchronisation est déjà en cours. </strong>}
              {syncError.message}
            </Alert>
          )}
          {!syncError && <ErrorAlert error={sync.error} />}
        </section>

        <AdminTimetableCard />

        <div className="grid-2">
          <section className="card">
            <h2>Dernière synchronisation</h2>
            {status.isPending ? <SkeletonRows count={3} /> : status.isError ? <ErrorAlert error={status.error} /> : status.data.lastRun ? (
              <RunDetails run={status.data.lastRun} />
            ) : (
              <p className="muted">Aucune synchronisation pour le moment.</p>
            )}
          </section>
          <section className="card">
            <h2>Dernière réussie</h2>
            {status.isPending ? <SkeletonRows count={3} /> : status.isError ? null : status.data.lastSuccessfulRun ? (
              <RunDetails run={status.data.lastSuccessfulRun} />
            ) : (
              <p className="muted">Aucune synchronisation réussie.</p>
            )}
          </section>
        </div>

        <section className="card">
          <h2>Historique</h2>
          {runs.isPending ? <SkeletonRows count={3} /> : runs.isError ? <ErrorAlert error={runs.error} /> : runs.data.length === 0 ? (
            <p className="muted">Aucune synchronisation.</p>
          ) : (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Date</th><th>Résultat</th><th>Reçues</th><th>Créées</th><th>Réactivées</th>
                    <th>Désactivées</th><th>Étudiants rattachés</th><th>À rechoisir</th>
                  </tr>
                </thead>
                <tbody>
                  {runs.data.map((r) => (
                    <tr key={r.runId}>
                      <td>{formatDateTime(r.finishedAt)}</td>
                      <td><RunBadge run={r} /></td>
                      <td>{r.received}</td><td>{r.created}</td><td>{r.reactivated}</td><td>{r.deactivated}</td>
                      <td>{r.studentsReassigned}</td><td>{r.studentsFlaggedForReselection}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>

        <section className="card danger-zone">
          <h2>Nouvelle année universitaire</h2>
          <p className="muted">
            Oblige tous les étudiants (et délégués) à rechoisir leur classe à leur prochaine visite. Elle est déclenchée
            automatiquement quand EduPage publie une nouvelle année ; ce bouton sert à la forcer.
          </p>
          {newYear.isSuccess && (
            <Alert kind="success">{newYear.data.affectedStudents} étudiant(s) devront rechoisir leur classe.</Alert>
          )}
          <ErrorAlert error={newYear.error} />
          <Button variant="danger" loading={newYear.isPending} style={{ marginTop: ".75rem" }}
            onClick={() => {
              void confirmAction({ title: "Tous les étudiants devront rechoisir leur classe. Continuer ?", danger: true }).then((ok) => { if (ok) newYear.mutate(); });
            }}>
            Démarrer une nouvelle année
          </Button>
        </section>
      </div>
    </main>
  );
}

function RunBadge({ run }: { run: Run }) {
  if (run.succeeded) return <span className="badge badge-success">Réussie</span>;
  if (run.guardTriggered) return <span className="badge badge-warning">Garde-fou</span>;
  return <span className="badge badge-danger">Échec</span>;
}

function RunDetails({ run }: { run: Run }) {
  return (
    <div>
      <p className="small muted" style={{ display: "flex", gap: ".5rem", alignItems: "center", flexWrap: "wrap" }}>
        <RunBadge run={run} /> {formatDateTime(run.finishedAt)}
      </p>
      {run.error && <Alert kind={run.succeeded ? "warning" : "error"}>{run.error}</Alert>}
      {run.academicYearChanged && (
        <Alert kind="warning">
          Nouvelle année EduPage détectée ({run.previousEdupageYear ?? "?"} → nouvelle) : les étudiants doivent rechoisir leur classe.
        </Alert>
      )}
      {(run.succeeded || run.received > 0) && <div className="stats">
        <Stat label="Reçues" value={run.received} />
        <Stat label="Actives avant" value={run.activeBefore} />
        <Stat label="Créées" value={run.created} />
        <Stat label="Mises à jour" value={run.updated} />
        <Stat label="Réactivées" value={run.reactivated} />
        <Stat label="Désactivées" value={run.deactivated} />
        <Stat label="Inchangées" value={run.unchanged} />
        <Stat label="Étudiants rattachés" value={run.studentsReassigned ?? 0} />
        <Stat label="À rechoisir" value={run.studentsFlaggedForReselection ?? 0} />
      </div>}
      <Details title="Classes remplacées (étudiants rattachés)" items={run.reassignedGroups} />
      <Details title="Classes disparues sans remplaçante" items={run.groupsWithoutReplacement} />
      <Details title="Noms non reconnus (hors arbre)" items={run.unparsedNames} />
    </div>
  );
}

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="stat">
      <b>{value}</b>
      <span>{label}</span>
    </div>
  );
}

function Details({ title, items }: { title: string; items?: string[] | null }) {
  if (!items || items.length === 0) return null;
  return (
    <details style={{ marginTop: ".5rem" }}>
      <summary>{title} ({items.length})</summary>
      <ul className="small">{items.map((i) => <li key={i}>{i}</li>)}</ul>
    </details>
  );
}
