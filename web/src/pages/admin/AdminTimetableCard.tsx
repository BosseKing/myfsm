import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, call, type Schemas } from "../../api/client";
import { Alert, Button, ErrorAlert, Loading } from "../../components/ui";
import { formatDate, formatDateTime } from "../../format";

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

  if (status.isPending) return <section className="card"><h2>Emploi du temps</h2><Loading /></section>;
  if (status.isError) return <section className="card"><h2>Emploi du temps</h2><ErrorAlert error={status.error} /></section>;
  const { current, rejected } = status.data;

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
                if (confirm(`Appliquer quand même cet emploi du temps (${rejected.sessionCount} séances au lieu de ${rejected.previousSessionCount ?? 0}) ?`)) {
                  force.mutate(rejected.id);
                }
              }}>
              Appliquer quand même
            </Button>
          </div>
        </Alert>
      )}

      {!current ? (
        <p className="muted">Aucun emploi du temps importé pour l'instant : lancez une synchronisation.</p>
      ) : (
        <CurrentVersion version={current} onInvert={() => {
          const next = !current.parityInverted;
          if (confirm(next ? "Inverser les semaines A et B ?" : "Revenir à l'alternance par défaut ?")) parity.mutate(next);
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

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="stat">
      <b>{value}</b>
      <span>{label}</span>
    </div>
  );
}
