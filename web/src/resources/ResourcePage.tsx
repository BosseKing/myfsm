import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert, Loading } from "../components/ui";
import { formatDate, formatDateTime } from "../format";
import { statusLabel, VerifyGate } from "./components";
import { fileLabel, isForbidden, levelLabel, REASONS, reasonLabel, typeLine, type ReportReason } from "./resources";
import { confirmAction } from "../components/Feedback";

/** Détail : aperçu (PDF, image), téléchargement par URL signée, signalement, modération. */
export function ResourcePage() {
  const { id = "" } = useParams();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const detail = useQuery({ queryKey: ["resources", "detail", id], queryFn: () => call(api.GET("/api/resources/{id}", { params: { path: { id } } })), retry: false });
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [reporting, setReporting] = useState(false);
  const [reported, setReported] = useState(false);

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ["resources"] });
  };

  const preview = useMutation({
    mutationFn: () => call(api.GET("/api/resources/{id}/preview", { params: { path: { id } } })),
    onSuccess: (r) => setPreviewUrl(r.url),
  });
  const download = useMutation({
    mutationFn: () => call(api.POST("/api/resources/{id}/download", { params: { path: { id } } })),
    onSuccess: (r) => {
      window.location.assign(r.url); // pièce jointe : le navigateur enregistre le fichier
      refresh();
    },
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/resources/{id}", { params: { path: { id } } })),
    onSuccess: () => { refresh(); navigate("/ressources/mes-depots", { replace: true }); },
  });

  if (detail.isPending) return <main className="page"><Loading /></main>;
  if (detail.isError) return <main className="page">{isForbidden(detail.error) ? <VerifyGate /> : <ErrorAlert error={detail.error} />}</main>;

  const d = detail.data;
  const r = d.resource;
  const online = r.status === "Visible";

  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <p className="home-date">
            <Link to={`/ressources/matiere/${r.subjectKey}?filiere=${r.program}&niveau=${r.level}`}>{r.subjectName}</Link> · {r.program} · {levelLabel(r.level)}
          </p>
          <h1>{r.title}</h1>
          <p className="res-type res-type-lg">{typeLine(r)}</p>
        </div>
      </header>

      {r.status !== "Visible" && (
        <Alert kind={r.status === "Retiree" ? "error" : "warning"}>
          <strong>{statusLabel(r.status)}.</strong>{d.removalReason && <> Motif : {d.removalReason}</>}
        </Alert>
      )}

      <div className="res-detail">
        <section className="res-viewer">
          {previewUrl ? (
            r.fileKind === "Pdf"
              ? <iframe src={previewUrl} title={`Aperçu : ${r.title}`} />
              : <img src={previewUrl} alt={`Aperçu : ${r.title}`} />
          ) : (
            <div className="res-viewer-empty">
              <Icon name="file" size={36} />
              <p>{fileLabel(r)}</p>
              {r.status === "Retiree"
                ? <p className="muted small">Fichier retiré : il n'est plus disponible.</p>
                : r.previewable
                  ? <Button variant="secondary" loading={preview.isPending} onClick={() => preview.mutate()}>Voir l'aperçu</Button>
                  : <p className="muted small">Aperçu indisponible pour ce format : télécharge le fichier.</p>}
              <ErrorAlert error={preview.error} />
            </div>
          )}
        </section>

        <aside className="res-side">
          <div className="card">
            {r.status !== "Retiree" && (
              <Button block loading={download.isPending} onClick={() => download.mutate()}>
                <Icon name="arrowDown" size={18} /> Télécharger
              </Button>
            )}
            <ErrorAlert error={download.error} />
            <dl className="kv res-kv">
              <dt>Déposé par</dt>
              <dd>{r.uploader} {r.uploaderIsTeacher && <span className="res-teacher">Enseignant</span>}</dd>
              <dt>Date</dt><dd>{formatDate(r.createdAt)}</dd>
              <dt>Fichier</dt><dd>{fileLabel(r)}</dd>
              <dt>Téléchargé</dt><dd>{r.downloadCount} fois</dd>
            </dl>
            {d.description && <p className="res-description">{d.description}</p>}
          </div>

          {d.isMine && r.status !== "Retiree" && (
            <div className="actions">
              <Link className="btn btn-secondary btn-small" to={`/ressources/${r.id}/modifier`}>Modifier</Link>
              <Button variant="secondary" size="small" loading={remove.isPending}
                onClick={() => void confirmAction({ title: "Supprimer définitivement cette ressource ?", danger: true }).then((ok) => { if (ok) remove.mutate(); })}>Supprimer</Button>
            </div>
          )}

          {!d.isMine && online && !d.reportedByMe && !reported && (
            reporting ? <ReportForm id={r.id} onDone={() => { setReporting(false); setReported(true); refresh(); }} onCancel={() => setReporting(false)} />
              : <button type="button" className="btn-link small res-report-link" onClick={() => setReporting(true)}><Icon name="flag" size={16} /> Signaler</button>
          )}
          {(d.reportedByMe || reported) && <p className="muted small">Merci, ton signalement a été transmis aux modérateurs.</p>}

          {d.canModerate && <ModerationPanel id={r.id} status={r.status} reportCount={d.reportCount} onChange={refresh} />}
        </aside>
      </div>
    </main>
  );
}

function ReportForm({ id, onDone, onCancel }: { id: string; onDone: () => void; onCancel: () => void }) {
  const [reason, setReason] = useState<ReportReason>("HorsSujet");
  const [comment, setComment] = useState("");
  const report = useMutation({
    mutationFn: () => call(api.POST("/api/resources/{id}/reports", { params: { path: { id } }, body: { reason, comment: comment || null } })),
    onSuccess: onDone,
  });
  return (
    <form className="card form" onSubmit={(e) => { e.preventDefault(); report.mutate(); }}>
      <h2>Signaler cette ressource</h2>
      <fieldset className="radio-list">
        {REASONS.map(([key, label]) => (
          <label key={key}><input type="radio" name="reason" checked={reason === key} onChange={() => setReason(key)} /> {label}</label>
        ))}
      </fieldset>
      <label className="field">
        <span>Précision (facultatif)</span>
        <textarea rows={2} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} />
      </label>
      <ErrorAlert error={report.error} />
      <div className="actions">
        <Button type="submit" size="small" loading={report.isPending}>Envoyer</Button>
        <Button type="button" variant="secondary" size="small" onClick={onCancel}>Annuler</Button>
      </div>
    </form>
  );
}

function ModerationPanel({ id, status, reportCount, onChange }: { id: string; status: string; reportCount: number; onChange: () => void }) {
  const [reason, setReason] = useState<ReportReason>("HorsSujet");
  const [note, setNote] = useState("");
  const history = useQuery({ queryKey: ["resources", "history", id], queryFn: () => call(api.GET("/api/resources/{id}/moderation/history", { params: { path: { id } } })) });
  const done = () => { onChange(); void history.refetch(); setNote(""); };
  const removeIt = useMutation({
    mutationFn: () => call(api.POST("/api/resources/{id}/moderation/remove", { params: { path: { id } }, body: { reason, note } })),
    onSuccess: done,
  });
  const restore = useMutation({
    mutationFn: () => call(api.POST("/api/resources/{id}/moderation/restore", { params: { path: { id } }, body: { reason: null, note: note || null } })),
    onSuccess: done,
  });
  const live = status === "Visible" || status === "Masquee";

  return (
    <section className="card">
      <h2>Modération</h2>
      {reportCount > 0 && <p className="small">{reportCount} signalement{reportCount > 1 ? "s" : ""} actif{reportCount > 1 ? "s" : ""}.</p>}
      {live && (
        <div className="form">
          <label className="field">
            <span>Motif</span>
            <select value={reason} onChange={(e) => setReason(e.target.value as ReportReason)}>
              {REASONS.map(([key, label]) => <option key={key} value={key}>{label}</option>)}
            </select>
          </label>
          <label className="field">
            <span>Explication (visible par l'auteur)</span>
            <textarea rows={2} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
          </label>
          <ErrorAlert error={removeIt.error ?? restore.error} />
          <div className="actions">
            <Button size="small" disabled={!note.trim()} loading={removeIt.isPending}
              onClick={() => void confirmAction({ title: "Retirer cette ressource ? L'action est tracée.", danger: true }).then((ok) => { if (ok) removeIt.mutate(); })}>Retirer</Button>
            {(status === "Masquee" || reportCount > 0) && (
              <Button variant="secondary" size="small" loading={restore.isPending} onClick={() => restore.mutate()}>Remettre en ligne</Button>
            )}
          </div>
        </div>
      )}
      {history.data && history.data.length > 0 && (
        <ol className="res-history">
          {history.data.map((h, i) => (
            <li key={i}>
              <strong>{h.action === "Retrait" ? "Retirée" : h.action === "Restauration" ? "Remise en ligne" : "Masquée automatiquement"}</strong>
              <span className="muted small"> · {h.moderatorName} · {formatDateTime(h.createdAt)}</span>
              {(h.reason || h.note) && <p className="small">{[h.reason ? reasonLabel(h.reason) : null, h.note].filter(Boolean).join(" — ")}</p>}
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
