import "./classroom.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { confirmAction, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert } from "../components/ui";
import { formatDate } from "../format";
import { formatSize, useClassroomMe } from "./classroom";

/** Administration du Classroom : enseignants pilotes, cours créé pour un enseignant. */
export function AdminClassroomPage() {
  const me = useClassroomMe();
  const queryClient = useQueryClient();
  const pilots = useQuery({ queryKey: ["classroom", "pilots"], queryFn: () => call(api.GET("/api/admin/classroom/pilots")), enabled: !!me.data?.enabled });
  const [q, setQ] = useState("");
  const options = useQuery({
    queryKey: ["classroom", "teacher-options", q],
    queryFn: () => call(api.GET("/api/classroom/teacher-options", { params: { query: { q } } })),
    enabled: !!me.data?.enabled && q.trim().length >= 2,
  });
  const add = useMutation({
    mutationFn: (userId: string) => call(api.PUT("/api/admin/classroom/pilots/{userId}", { params: { path: { userId } } })),
    onSuccess: (d) => { queryClient.setQueryData(["classroom", "pilots"], d); setQ(""); toast("Enseignant ajouté au pilote : il peut créer des cours."); },
  });
  const remove = useMutation({
    mutationFn: (userId: string) => call(api.DELETE("/api/admin/classroom/pilots/{userId}", { params: { path: { userId } } })),
    onSuccess: (d) => { queryClient.setQueryData(["classroom", "pilots"], d); toast("Autorisation retirée (ses cours existants restent)."); },
  });
  return (
    <main className="page page-admin">
      <header className="page-header">
        <h1>Classroom</h1>
        <p>Phase pilote : seuls les enseignants autorisés ici créent des cours.</p>
      </header>
      {me.data && !me.data.enabled ? (
        <div className="card"><p><strong>Le Classroom est désactivé.</strong> <span className="muted">Activez-le avec <code>CLASSROOM_ENABLED=true</code> puis redémarrez l'API.</span></p></div>
      ) : (
        <div className="stack">
          <section className="card settings-card">
            <div className="card-title">
              <h2>Enseignants pilotes</h2>
              <Link to="/admin/classroom/nouveau-cours" className="btn btn-small"><Icon name="plus" size={16} /> Créer un cours pour un enseignant</Link>
            </div>
            {pilots.isPending ? <SkeletonRows count={3} /> : (
              <ul className="settings-list">
                {pilots.data?.length === 0 && <li className="muted small">Aucun enseignant pour l'instant.</li>}
                {pilots.data?.map((p) => (
                  <li key={p.userId}>
                    <span><strong>{p.name}</strong> <span className="muted small">depuis le {formatDate(p.addedAt)} · {p.courseCount} cours</span></span>
                    <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Retirer ${p.name} du pilote ?`, message: "Ses cours existants restent ; il ne pourra plus en créer.", danger: true }).then((ok) => { if (ok) remove.mutate(p.userId); })}>Retirer</Button>
                  </li>
                ))}
              </ul>
            )}
            <label className="field">
              <span>Ajouter un enseignant</span>
              <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Nom de l'enseignant" autoComplete="off" />
            </label>
            {options.data && (
              <ul className="cl-options">
                {options.data.length === 0 && <li className="muted small">Aucun compte enseignant trouvé.</li>}
                {options.data.map((o) => (
                  <li key={o.userId}>
                    {o.isPilot ? <span className="muted">{o.name} (déjà pilote)</span> : <button type="button" className="btn-link" onClick={() => add.mutate(o.userId)}>{o.name}</button>}
                  </li>
                ))}
              </ul>
            )}
            <ErrorAlert error={pilots.error ?? add.error ?? remove.error} />
          </section>
          <StorageCard />
        </div>
      )}
    </main>
  );
}

/** Stockage (R2 : 10 Go gratuits pour les ressources, les vidéos et les rendus), avec l'alerte à 80 %. */
export function StorageCard() {
  const report = useQuery({ queryKey: ["admin", "storage"], queryFn: () => call(api.GET("/api/admin/storage")) });
  const r = report.data;
  return (
    <section className="card settings-card" aria-label="Stockage">
      <h2>Stockage</h2>
      {report.isPending ? <SkeletonRows count={2} avatar={false} /> : report.isError ? <ErrorAlert error={report.error} /> : r && (
        <>
          {r.alert && <p className="cl-note"><Icon name="alert" size={16} /> Plus de 80 % de l'espace est utilisé : pensez à faire de la place ou à augmenter l'offre.</p>}
          <div className="cl-meter" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(r.ratio * 100)} aria-label="Espace utilisé">
            <span style={{ width: `${Math.min(100, Math.round(r.ratio * 100))}%` }} className={r.alert ? "is-alert" : undefined} />
          </div>
          <p className="small tabular"><strong>{formatSize(r.totalBytes)}</strong> utilisés sur {formatSize(r.quotaBytes)} ({Math.round(r.ratio * 100)} %)</p>
          <ul className="settings-list">
            {r.areas.map((a) => <li key={a.area}><span className="settings-label">{a.area}</span><span className="settings-value tabular">{formatSize(a.bytes)}</span></li>)}
          </ul>
          {r.courses.length > 0 && (
            <>
              <h3 className="cl-sub">Cours les plus lourds (plafond 2 Go chacun)</h3>
              <ul className="settings-list">
                {r.courses.slice(0, 8).map((c) => (
                  <li key={c.courseId}>
                    <span>{c.title}</span>
                    <span className="settings-value tabular">{formatSize(c.bytes)}{c.ratio >= 0.8 && <span className="badge badge-warning">{Math.round(c.ratio * 100)} %</span>}</span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </>
      )}
    </section>
  );
}
