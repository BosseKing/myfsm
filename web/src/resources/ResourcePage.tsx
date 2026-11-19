import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { BackLink, PersonAvatar, SocialCard } from "../components/Social";
import { DetailSkeleton } from "../announcements/AnnouncementPage";
import "../components/detail.css";
import { formatDate, formatDateTime } from "../format";
import { statusLabel, VerifyGate } from "./components";
import { fileLabel, isForbidden, levelLabel, REASONS, reasonLabel, typeLine, type ReportReason } from "./resources";
import { confirmAction, Skeleton, toast } from "../components/Feedback";

/**
 * Ressource : une carte (déposant, type · date, titre, description, aperçu intégré), puis sur ordinateur une colonne
 * avec « Télécharger » et les informations. Sur mobile, « Télécharger » reste en bas de l'écran.
 */
export function ResourcePage() {
  const { id = "" } = useParams();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const detail = useQuery({ queryKey: ["resources", "detail", id], queryFn: () => call(api.GET("/api/resources/{id}", { params: { path: { id } } })), retry: false });
  const [reporting, setReporting] = useState(false);
  const [reported, setReported] = useState(false);
  // Les navigateurs mobiles n'affichent pas un PDF intégré : bouton qui ouvre l'aperçu dans un onglet.
  const narrow = typeof window !== "undefined" && matchMedia("(max-width: 719px)").matches;

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ["resources"] });
  };
  const r0 = detail.data?.resource;
  // Aperçu chargé dès l'ouverture (PDF, image), sans clic supplémentaire.
  const preview = useQuery({
    queryKey: ["resources", "preview", id],
    queryFn: () => call(api.GET("/api/resources/{id}/preview", { params: { path: { id } } })),
    enabled: !!r0 && r0.previewable && r0.status !== "Retiree",
    staleTime: 4 * 60_000,
    retry: false,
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
    onSuccess: () => { refresh(); toast("Ressource supprimée."); navigate("/ressources/mes-depots", { replace: true }); },
  });

  if (detail.isPending) return <main className="page page-detail"><BackLink to="/ressources">Ressources</BackLink><DetailSkeleton /></main>;
  if (detail.isError) return <main className="page"><BackLink to="/ressources">Ressources</BackLink>{isForbidden(detail.error) ? <VerifyGate /> : <ErrorAlert error={detail.error} />}</main>;

  const d = detail.data;
  const r = d.resource;
  const online = r.status === "Visible";
  const canDownload = r.status !== "Retiree";
  const alreadyReported = d.reportedByMe || reported;
  const downloadButton = (
    <Button block loading={download.isPending} onClick={() => download.mutate()}>
      <Icon name="arrowDown" size={18} /> Télécharger · {fileLabel(r)}
    </Button>
  );

  return (
    <main className={`page page-detail${canDownload ? " has-sticky-action" : ""}`}>
      <BackLink to={`/ressources/matiere/${r.subjectKey}?filiere=${r.program}&niveau=${r.level}`}>{r.subjectName}</BackLink>
      <div className="detail-layout">
        <div className="detail-main">
          <SocialCard className="detail-card"
            avatar={<PersonAvatar name={r.uploader} size={44} />}
            title={<>{r.uploader} {r.uploaderIsTeacher && <span className="role-badge">Enseignant</span>}</>}
            subtitle={<><span>{typeLine(r)}</span><span>{formatDate(r.createdAt)}</span></>}
            menu={[
              d.isMine && r.status !== "Retiree" && { label: "Modifier", icon: "feed", to: `/ressources/${r.id}/modifier` },
              !d.isMine && online && !alreadyReported && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
              d.isMine && r.status !== "Retiree" && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer définitivement cette ressource ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
            ]}
            stats={<><span><Icon name="arrowDown" size={15} /> {r.downloadCount} téléchargement{r.downloadCount > 1 ? "s" : ""}</span><span>{r.subjectName} · {r.program} {levelLabel(r.level)}</span></>}
          >
            <h1>{r.title}</h1>
            {r.status !== "Visible" && (
              <Alert kind={r.status === "Retiree" ? "error" : "warning"}>
                <strong>{statusLabel(r.status)}.</strong>{d.removalReason && <> Motif : {d.removalReason}</>}
              </Alert>
            )}
            {d.description && <p className="info-text res-description-text">{d.description}</p>}
            <div className="s-media">
              <div className="file-preview res-preview">
                {r.status === "Retiree" ? (
                  <PreviewPlaceholder text="Fichier retiré : il n'est plus disponible." />
                ) : !r.previewable ? (
                  <PreviewPlaceholder text={`Aperçu indisponible pour ce format (${fileLabel(r)}) : télécharge le fichier.`} />
                ) : preview.isPending ? (
                  <Skeleton width="100%" height={360} radius={0} />
                ) : preview.isError ? (
                  <PreviewPlaceholder text="L'aperçu n'a pas pu être chargé. Tu peux télécharger le fichier." />
                ) : r.fileKind === "Pdf" && narrow ? (
                  <div className="res-preview-empty">
                    <span className="i-avatar" style={{ width: 56, height: 56 }}><Icon name="file" size={28} /></span>
                    <p className="muted small">{fileLabel(r)}</p>
                    <a className="btn btn-secondary" href={preview.data.url} target="_blank" rel="noopener noreferrer">Ouvrir l'aperçu</a>
                  </div>
                ) : r.fileKind === "Pdf" ? (
                  <>
                    <iframe src={preview.data.url} title={`Aperçu : ${r.title}`} />
                    <a className="res-preview-open" href={preview.data.url} target="_blank" rel="noopener noreferrer">Ouvrir l'aperçu dans un nouvel onglet</a>
                  </>
                ) : (
                  <img src={preview.data.url} alt={`Aperçu : ${r.title}`} />
                )}
              </div>
            </div>
            {alreadyReported && <p className="s-note"><Icon name="flag" size={14} /> Tu as signalé cette ressource.</p>}
            <ErrorAlert error={remove.error ?? download.error} />
          </SocialCard>
          {reporting && <ReportForm id={r.id} onDone={() => { setReporting(false); setReported(true); refresh(); toast("Merci, ton signalement a été transmis aux modérateurs."); }} onCancel={() => setReporting(false)} />}
        </div>

        <aside className="detail-aside">
          <section className="info-card" aria-label="Informations">
            {canDownload && <div className="res-download">{downloadButton}</div>}
            <dl className="info-rows">
              <div><dt>Matière</dt><dd>{r.subjectName}</dd></div>
              <div><dt>Filière</dt><dd>{r.program} · {levelLabel(r.level)}</dd></div>
              <div><dt>Type</dt><dd>{typeLine(r)}</dd></div>
              <div><dt>Fichier</dt><dd>{fileLabel(r)}</dd></div>
              <div><dt>Déposé le</dt><dd>{formatDate(r.createdAt)}</dd></div>
              <div><dt>Téléchargements</dt><dd>{r.downloadCount}</dd></div>
            </dl>
          </section>
          {d.canModerate && <ModerationPanel id={r.id} status={r.status} reportCount={d.reportCount} onChange={refresh} />}
        </aside>
      </div>
      {canDownload && <div className="sticky-action">{downloadButton}</div>}
    </main>
  );
}

function PreviewPlaceholder({ text }: { text: string }) {
  return (
    <div className="res-preview-empty">
      <span className="i-avatar" style={{ width: 56, height: 56 }}><Icon name="file" size={28} /></span>
      <p className="muted small">{text}</p>
    </div>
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
    <form className="info-card form" onSubmit={(e) => { e.preventDefault(); report.mutate(); }}>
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
    onSuccess: () => { done(); toast("Ressource retirée."); },
  });
  const restore = useMutation({
    mutationFn: () => call(api.POST("/api/resources/{id}/moderation/restore", { params: { path: { id } }, body: { reason: null, note: note || null } })),
    onSuccess: done,
  });
  const live = status === "Visible" || status === "Masquee";

  return (
    <section className="info-card">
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
