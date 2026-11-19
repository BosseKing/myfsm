import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { Alert, Button, ErrorAlert } from "../../components/ui";
import { formatDate, formatDateTime } from "../../format";
import { confirmAction, SkeletonRows } from "../../components/Feedback";

type Version = Schemas["TimetableVersionDto"];

export const timetableStatusKey = ["admin", "timetable", "status"] as const;

/** Emploi du temps importé : chiffres, alternance A/B, import bloqué par le garde-fou. */
export function AdminTimetableCard() {
  const queryClient = useQueryClient();
  const status = useQuery({ queryKey: timetableStatusKey, queryFn: () => call(api.GET("/api/admin/timetable/status")) });

  const onDone = (data: Schemas["TimetableAdminStatusResponse"]) => {
    queryClient.setQueryData(timetableStatusKey, data);
    void queryClient.invalidateQueries({ queryKey: ["timetable"] });
  };

  const parity = useMutation({
    mutationFn: (inverted: boolean) => call(api.POST("/api/admin/timetable/week-parity", { body: { inverted } })),
    onSuccess: onDone,
  });
  const force = useMutation({
    mutationFn: (versionId: string) => call(api.POST("/api/admin/timetable/versions/{versionId}/apply", { params: { path: { versionId } } })),
    onSuccess: onDone,
  });

  if (status.isPending) return <section className="card"><h2>Emploi du temps</h2><SkeletonRows count={3} /></section>;
  if (status.isError) return <section className="card"><h2>Emploi du temps</h2><ErrorAlert error={status.error} /></section>;
  const { current, rejected, autoFetch } = status.data;

  return (
    <section className="card">
      <h2>Emploi du temps</h2>

      {rejected && (
        <Alert kind="warning">
          <strong>Import bloqué par le garde-fou</strong> ({formatDateTime(rejected.fetchedAt)}) : {rejected.rejectionReason}
          <div className="stats">
            <Stat label="Séances avant" value={rejected.previousSessionCount ?? 0} />
            <Stat label="Séances après" value={rejected.sessionCount} />
            <Stat label="Classes" value={rejected.classCount} />
          </div>
          <ErrorAlert error={force.error} />
          <div className="actions">
            <Button variant="danger" size="small" loading={force.isPending}
              onClick={() => {
                void confirmAction({ title: `Appliquer quand même cet emploi du temps (${rejected.sessionCount} séances au lieu de ${rejected.previousSessionCount ?? 0}) ?` }).then((ok) => { if (ok) {
                  force.mutate(rejected.id);
                }; });}}>
              Appliquer quand même
            </Button>
          </div>
        </Alert>
      )}

      {!current && <AutoFetchStatus autoFetch={autoFetch} />}

      {!current ? (
        <p className="muted">Aucun emploi du temps importé pour l'instant.</p>
      ) : (
        <CurrentVersion version={current} onInvert={() => {
          const next = !current.parityInverted;
          void confirmAction({ title: next ? "Inverser les semaines A et B ?" : "Revenir à l'alternance par défaut ?" }).then((ok) => { if (ok) parity.mutate(next); });
        }} inverting={parity.isPending} error={parity.error} />
      )}
    </section>
  );
}

function CurrentVersion({ version, onInvert, inverting, error }: { version: Version; onInvert: () => void; inverting: boolean; error: unknown }) {
  return (
    <div>
      <p className="small muted" style={{ display: "flex", gap: ".5rem", alignItems: "center", flexWrap: "wrap" }}>
        <span className="badge badge-success">En vigueur</span>
        {version.label}
        {version.forcedByAdmin && <span className="badge badge-warning">Appliqué de force</span>}
      </p>
      <dl className="kv">
        <dt>Validité</dt>
        <dd>{version.validFrom ? `${formatDate(version.validFrom)} → ${formatDate(version.validTo)}` : "non indiquée"}</dd>
        <dt>Récupéré</dt>
        <dd>{formatDateTime(version.fetchedAt)}</dd>
      </dl>
      <div className="stats">
        <Stat label="Séances" value={version.sessionCount} />
        <Stat label="Classes" value={version.classCount} />
      </div>
      <Alert kind="info">
        Semaine en cours : <strong>semaine {version.currentWeekParity}</strong>. La semaine A de référence est celle du{" "}
        {formatDate(version.weekAnchor)}{version.parityInverted ? " (alternance inversée : elle est comptée comme semaine B)" : ""}.
      </Alert>
      <ErrorAlert error={error} />
      <div className="actions" style={{ marginTop: ".75rem" }}>
        <Button variant="secondary" size="small" loading={inverting} onClick={onInvert}>
          {version.parityInverted ? "Revenir à l'alternance par défaut" : "Inverser les semaines A et B"}
        </Button>
      </div>
    </div>
  );
}

/** Récupération automatique quand aucun emploi du temps n'existe (essais, arrêt après 24 h d'échecs). */
function AutoFetchStatus({ autoFetch }: { autoFetch: Schemas["TimetableAutoFetchDto"] }) {
  if (!autoFetch.enabled) {
    return <Alert kind="info">Récupération automatique désactivée (EduPage:Sync:FetchWhenMissing).</Alert>;
  }

  if (autoFetch.state === "Stopped") {
    return (
      <Alert kind="error">
        <strong>Récupération automatique arrêtée</strong> après 24 h d'échecs ({autoFetch.consecutiveFailures} essais depuis le{" "}
        {formatDateTime(autoFetch.failingSince)}). L'emploi du temps sera récupéré par la synchro nocturne, ou maintenant
        avec le bouton « Synchroniser depuis EduPage ».
        {autoFetch.lastError && <p className="small">Dernière erreur : {autoFetch.lastError}</p>}
      </Alert>
    );
  }

  if (autoFetch.state === "Retrying") {
    return (
      <Alert kind="info">
        <strong>EduPage ne répond pas.</strong> {autoFetch.consecutiveFailures} échec(s) depuis le {formatDateTime(autoFetch.failingSince)}.
        Prochain essai automatique : {formatDateTime(autoFetch.nextAttemptAt)}. Arrêt des essais après 24 h d'échecs.
        {autoFetch.lastError && <p className="small">Dernière erreur : {autoFetch.lastError}</p>}
      </Alert>
    );
  }

  return autoFetch.syncing ? <Alert kind="info">Récupération de l'emploi du temps en cours…</Alert> : null;
}

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="stat">
      <b>{value}</b>
      <span>{label}</span>
    </div>
  );
}
