import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert, Loading } from "../components/ui";
import { formatDateTime } from "../format";
import {
  attachmentLabel, categoryLabel, contentReasonLabel, CONTENT_REASONS, formatRelative,
  type AnnouncementDetail, type CommentDto, type ReportReason,
} from "./announcements";
import { Markdown, ReportBox, RoleBadge } from "./components";
import { confirmAction } from "../components/Feedback";

/** Détail d'une annonce : texte, pièces jointes, historique, commentaires, signalement, modération (admin). */
export function AnnouncementPage() {
  const { id = "" } = useParams();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const detail = useQuery({
    queryKey: ["announcements", "detail", id],
    queryFn: () => call(api.GET("/api/announcements/{id}", { params: { path: { id } } })),
    retry: false,
  });
  const [showHistory, setShowHistory] = useState(false);
  const [reporting, setReporting] = useState(false);
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["announcements"] });

  const report = useMutation({
    mutationFn: (v: { reason: ReportReason; comment: string | null }) =>
      call(api.POST("/api/announcements/{id}/reports", { params: { path: { id } }, body: v })),
    onSuccess: () => { setReporting(false); refresh(); },
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/announcements/{id}", { params: { path: { id } } })),
    onSuccess: () => {
      refresh();
      void queryClient.invalidateQueries({ queryKey: ["feed"] });
      navigate("/annonces/mes-annonces", { replace: true });
    },
  });
  const toggleComments = useMutation({
    mutationFn: (enabled: boolean) =>
      call(api.PUT("/api/announcements/{id}/comments-enabled", { params: { path: { id } }, body: { enabled } })),
    onSuccess: (d) => queryClient.setQueryData(["announcements", "detail", id], d),
  });

  if (detail.isPending) return <main className="page"><Loading /></main>;
  if (detail.isError) return <main className="page"><ErrorAlert error={detail.error} /><Link to="/">Retour au fil</Link></main>;

  const d = detail.data;
  const a = d.announcement;
  const online = a.status === "Visible";

  return (
    <main className="page page-wide-md">
      <p className="home-date"><Link to="/">Fil</Link></p>
      <article className="ann-detail">
        <header className="ann-head">
          <p className="ann-line">
            <span>{categoryLabel(a.category)}</span><span aria-hidden>·</span><span className="ann-targets">{a.targets.join(", ")}</span>
          </p>
          <h1>{a.title}</h1>
          <p className="ann-meta">
            <span className="ann-author">{a.authorName} <RoleBadge role={a.authorRole} /></span>
            <span title={formatDateTime(a.createdAt)}>{formatRelative(a.createdAt)}</span>
            {a.editedAt && (
              <button type="button" className="btn-link small" aria-expanded={showHistory} onClick={() => setShowHistory((v) => !v)}>
                modifiée {formatRelative(a.editedAt)}
              </button>
            )}
          </p>
          {a.isPinned && a.pinnedUntil && (
            <p className="ann-pin"><Icon name="pin" size={15} /> Épinglée en haut du fil jusqu'au {formatDateTime(a.pinnedUntil)}</p>
          )}
        </header>

        {a.status === "Retiree" && (
          <Alert kind="error"><strong>Retirée par l'administration.</strong>{d.removalReason && <> Motif : {d.removalReason}</>}</Alert>
        )}
        {online && a.isExpired && <Alert kind="info">Cette annonce a expiré : elle n'apparaît plus dans le fil.</Alert>}
        {online && !a.isExpired && a.expiresAt && <p className="muted small">Disparaîtra du fil le {formatDateTime(a.expiresAt)}.</p>}

        {showHistory && <Revisions id={id} />}

        <div className="card ann-body"><Markdown source={d.body} /></div>

        {d.attachments.length > 0 && <Attachments id={id} detail={d} />}

        {d.canEdit && (
          <div className="actions">
            <Link className="btn btn-secondary btn-small" to={`/annonces/${id}/modifier`}>Modifier</Link>
            <Button variant="secondary" size="small" loading={toggleComments.isPending} onClick={() => toggleComments.mutate(!d.commentsEnabled)}>
              {d.commentsEnabled ? "Désactiver les commentaires" : "Réactiver les commentaires"}
            </Button>
            <Button variant="secondary" size="small" loading={remove.isPending}
              onClick={() => void confirmAction({ title: "Supprimer définitivement cette annonce ?", danger: true }).then((ok) => { if (ok) remove.mutate(); })}>Supprimer</Button>
          </div>
        )}
        {d.canEdit && d.reportCount > 0 && <p className="muted small">{d.reportCount} signalement{d.reportCount > 1 ? "s" : ""} transmis à l'administration.</p>}
        <ErrorAlert error={remove.error ?? toggleComments.error} />

        {!a.isMine && online && !d.reportedByMe && !report.isSuccess && (
          reporting
            ? <ReportBox title="Signaler cette annonce" pending={report.isPending} error={report.error}
                onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />
            : <button type="button" className="btn-link small report-link" onClick={() => setReporting(true)}><Icon name="flag" size={16} /> Signaler</button>
        )}
        {(d.reportedByMe || report.isSuccess) && <p className="muted small">Merci, ton signalement a été transmis à l'administration.</p>}

        {d.canModerate && <AdminPanel id={id} detail={d} onChange={refresh} />}

        {online && <Comments id={id} detail={d} />}
      </article>
    </main>
  );
}

function Revisions({ id }: { id: string }) {
  const revisions = useQuery({
    queryKey: ["announcements", "revisions", id],
    queryFn: () => call(api.GET("/api/announcements/{id}/revisions", { params: { path: { id } } })),
  });
  if (revisions.isPending) return <Loading />;
  if (revisions.isError) return <ErrorAlert error={revisions.error} />;
  return (
    <section className="card">
      <h2>Versions précédentes</h2>
      <ol className="ann-history">
        {revisions.data.map((r, i) => (
          <li key={i}>
            <p className="muted small">Publiée {formatDateTime(r.publishedAt)} · remplacée {formatDateTime(r.replacedAt)} · {categoryLabel(r.category)}</p>
            <strong>{r.title}</strong>
            <Markdown source={r.body} />
          </li>
        ))}
      </ol>
    </section>
  );
}

function Attachments({ id, detail }: { id: string; detail: AnnouncementDetail }) {
  const [preview, setPreview] = useState<{ fileId: string; url: string; kind: string } | null>(null);
  const open = useMutation({
    mutationFn: (fileId: string) => call(api.GET("/api/announcements/{id}/files/{fileId}/preview", { params: { path: { id, fileId } } })),
    onSuccess: (r, fileId) => setPreview({ fileId, url: r.url, kind: detail.attachments.find((f) => f.id === fileId)?.kind ?? "" }),
  });
  const download = useMutation({
    mutationFn: (fileId: string) => call(api.POST("/api/announcements/{id}/files/{fileId}/download", { params: { path: { id, fileId } } })),
    onSuccess: (r) => window.location.assign(r.url),
  });
  return (
    <section className="ann-files" aria-label="Pièces jointes">
      <h2 className="feed-section-title">Pièces jointes</h2>
      {detail.attachments.map((f) => (
        <div key={f.id} className="ann-file">
          <Icon name="file" />
          <span className="ann-file-main"><strong>{f.name}</strong><span className="muted small">{attachmentLabel(f)}</span></span>
          {f.previewable && (
            <Button variant="secondary" size="small" loading={open.isPending && open.variables === f.id}
              onClick={() => (preview?.fileId === f.id ? setPreview(null) : open.mutate(f.id))}>
              {preview?.fileId === f.id ? "Fermer" : "Aperçu"}
            </Button>
          )}
          <Button variant="secondary" size="small" aria-label={`Télécharger ${f.name}`} loading={download.isPending && download.variables === f.id}
            onClick={() => download.mutate(f.id)}><Icon name="arrowDown" size={16} /></Button>
        </div>
      ))}
      {preview && (
        <div className="res-viewer ann-viewer">
          {preview.kind === "Pdf" ? <iframe src={preview.url} title="Aperçu de la pièce jointe" /> : <img src={preview.url} alt="Aperçu de la pièce jointe" />}
        </div>
      )}
      <ErrorAlert error={open.error ?? download.error} />
    </section>
  );
}

/** Administration : retirer l'annonce (trace) ou classer les signalements sans suite. */
function AdminPanel({ id, detail, onChange }: { id: string; detail: AnnouncementDetail; onChange: () => void }) {
  const [reason, setReason] = useState<ReportReason>("Inapproprie");
  const [note, setNote] = useState("");
  const history = useQuery({
    queryKey: ["announcements", "moderation", id],
    queryFn: () => call(api.GET("/api/announcements/{id}/moderation/history", { params: { path: { id } } })),
  });
  const done = () => { onChange(); void history.refetch(); setNote(""); };
  const removeIt = useMutation({
    mutationFn: () => call(api.POST("/api/announcements/{id}/moderation/remove", { params: { path: { id } }, body: { reason, note } })),
    onSuccess: done,
  });
  const dismiss = useMutation({
    mutationFn: () => call(api.POST("/api/announcements/{id}/moderation/dismiss", { params: { path: { id } }, body: { reason: null, note: note || null } })),
    onSuccess: done,
  });
  const online = detail.announcement.status === "Visible";
  return (
    <section className="card">
      <h2>Modération</h2>
      {detail.reportCount > 0 && <p className="small">{detail.reportCount} signalement{detail.reportCount > 1 ? "s" : ""} actif{detail.reportCount > 1 ? "s" : ""}.</p>}
      {online && (
        <div className="form">
          <label className="field">
            <span>Motif</span>
            <select value={reason} onChange={(e) => setReason(e.target.value as ReportReason)}>
              {CONTENT_REASONS.map(([key, label]) => <option key={key} value={key}>{label}</option>)}
            </select>
          </label>
          <label className="field">
            <span>Explication (visible par l'auteur)</span>
            <textarea rows={2} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
          </label>
          <ErrorAlert error={removeIt.error ?? dismiss.error} />
          <div className="actions">
            <Button size="small" disabled={!note.trim()} loading={removeIt.isPending}
              onClick={() => void confirmAction({ title: "Retirer cette annonce ? L'action est tracée.", danger: true }).then((ok) => { if (ok) removeIt.mutate(); })}>Retirer</Button>
            {detail.reportCount > 0 && <Button variant="secondary" size="small" loading={dismiss.isPending} onClick={() => dismiss.mutate()}>Classer sans suite</Button>}
          </div>
        </div>
      )}
      {history.data && history.data.length > 0 && (
        <ol className="res-history">
          {history.data.map((h, i) => (
            <li key={i}>
              <strong>{h.action === "Retrait" ? "Retirée" : h.action === "Restauration" ? "Signalements classés" : h.action}</strong>
              <span className="muted small"> · {h.moderatorName} · {formatDateTime(h.createdAt)}</span>
              {(h.reason || h.note) && <p className="small">{[h.reason ? contentReasonLabel(h.reason) : null, h.note].filter(Boolean).join(" — ")}</p>}
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}

function Comments({ id, detail }: { id: string; detail: AnnouncementDetail }) {
  const queryClient = useQueryClient();
  const key = ["announcements", "comments", id];
  const comments = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/announcements/{id}/comments", { params: { path: { id } } })) });
  const [body, setBody] = useState("");
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: key });
    void queryClient.invalidateQueries({ queryKey: ["announcements", "detail", id] });
  };
  const post = useMutation({
    mutationFn: () => call(api.POST("/api/announcements/{id}/comments", { params: { path: { id } }, body: { body } })),
    onSuccess: () => { setBody(""); refresh(); },
  });

  const list = comments.data ?? [];
  return (
    <section className="ann-comments" id="commentaires" aria-label="Commentaires">
      <h2 className="feed-section-title">Commentaires{list.length > 0 && ` (${list.filter((c) => c.status === "Visible").length})`}</h2>
      {comments.isPending ? <Loading /> : comments.isError ? <ErrorAlert error={comments.error} /> : list.length === 0 ? (
        <p className="muted small">{detail.canComment ? "Pas encore de commentaire." : ""}</p>
      ) : (
        <ul className="comment-list">{list.map((c) => <CommentItem key={c.id} c={c} onChange={refresh} />)}</ul>
      )}

      {detail.canComment ? (
        <form className="comment-form" onSubmit={(e) => { e.preventDefault(); if (body.trim()) post.mutate(); }}>
          <label className="field">
            <span className="sr-only">Ton commentaire</span>
            <textarea rows={2} maxLength={1000} placeholder="Écrire un commentaire…" value={body} onChange={(e) => setBody(e.target.value)} />
          </label>
          <ErrorAlert error={post.error} />
          <div className="actions">
            <Button type="submit" size="small" disabled={!body.trim()} loading={post.isPending}>Commenter</Button>
            <span className="muted small">{body.length}/1000</span>
          </div>
        </form>
      ) : (
        <p className="muted small">L'auteur a désactivé les commentaires sur cette annonce.</p>
      )}
    </section>
  );
}

function CommentItem({ c, onChange }: { c: CommentDto; onChange: () => void }) {
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/comments/{id}", { params: { path: { id: c.id } } })),
    onSuccess: onChange,
  });
  const report = useMutation({
    mutationFn: (v: { reason: ReportReason; comment: string | null }) =>
      call(api.POST("/api/comments/{id}/reports", { params: { path: { id: c.id } }, body: v })),
    onSuccess: () => { setReporting(false); onChange(); },
  });
  return (
    <li className="comment">
      <p className="comment-head">
        <strong>{c.authorName}</strong> <RoleBadge role={c.authorRole} />
        <span className="muted small">{formatRelative(c.createdAt)}</span>
      </p>
      {c.status === "Masque" && <p className="ann-status">Masqué après des signalements : en attente d'un modérateur.</p>}
      <p className="comment-body">{c.body}</p>
      <div className="comment-actions">
        {c.canDelete && (
          <button type="button" className="btn-link small" disabled={remove.isPending}
            onClick={() => void confirmAction({ title: c.isMine ? "Supprimer ton commentaire ?" : "Supprimer ce commentaire de ton annonce ?", danger: true }).then((ok) => { if (ok) remove.mutate(); })}>
            Supprimer
          </button>
        )}
        {c.canReport && !reporting && <button type="button" className="btn-link small report-link" onClick={() => setReporting(true)}>Signaler</button>}
        {c.reportedByMe && <span className="muted small">Signalé</span>}
      </div>
      {reporting && (
        <ReportBox title="Signaler ce commentaire" pending={report.isPending} error={report.error}
          onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />
      )}
      <ErrorAlert error={remove.error} />
    </li>
  );
}
