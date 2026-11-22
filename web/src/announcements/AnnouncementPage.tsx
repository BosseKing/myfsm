import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { buildThreads, CommentBubble, CommentComposer, CommentSection, ReplyList } from "../components/Comments";
import { confirmAction, Skeleton, SkeletonCard, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { BackLink, PersonAvatar, SocialCard } from "../components/Social";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { formatDateTime } from "../format";
import {
  attachmentLabel, categoryLabel, contentReasonLabel, CONTENT_REASONS, formatRelative,
  type AnnouncementDetail, type CommentDto, type ReportReason,
} from "./announcements";
import { Markdown, ReportBox, RoleBadge } from "./components";

/**
 * Annonce : une carte (auteur, catégorie · cibles · date, titre, texte, pièces jointes, menu ⋯), puis les
 * commentaires. Sur ordinateur, la colonne de droite résume l'annonce (catégorie, cibles, épinglage, expiration)
 * et accueille la modération (admin).
 */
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
    onSuccess: () => { setReporting(false); refresh(); toast("Merci, ton signalement a été transmis à l'administration."); },
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/announcements/{id}", { params: { path: { id } } })),
    onSuccess: () => {
      refresh();
      void queryClient.invalidateQueries({ queryKey: ["feed"] });
      toast("Annonce supprimée.");
      navigate("/annonces/mes-annonces", { replace: true });
    },
  });
  const toggleComments = useMutation({
    mutationFn: (enabled: boolean) =>
      call(api.PUT("/api/announcements/{id}/comments-enabled", { params: { path: { id } }, body: { enabled } })),
    onSuccess: (d) => {
      queryClient.setQueryData(["announcements", "detail", id], d);
      toast(d.commentsEnabled ? "Commentaires réactivés." : "Commentaires désactivés.");
    },
  });

  if (detail.isPending) return <main className="page page-detail"><BackLink to="/">Fil</BackLink><DetailSkeleton /></main>;
  if (detail.isError) return <main className="page"><BackLink to="/">Fil</BackLink><ErrorAlert error={detail.error} /></main>;

  const d = detail.data;
  const a = d.announcement;
  const online = a.status === "Visible";
  const reported = d.reportedByMe || report.isSuccess;

  return (
    <main className="page page-detail">
      <BackLink to="/">Fil</BackLink>
      <div className="detail-layout">
        <div className="detail-main">
          <SocialCard className="detail-card"
            avatar={<PersonAvatar name={a.authorName} size={44} />}
            title={<>{a.authorName} <RoleBadge role={a.authorRole} /></>}
            subtitle={<>
              <span>{categoryLabel(a.category)}</span>
              <span className="ann-targets">{a.targets.join(", ")}</span>
              <span title={formatDateTime(a.createdAt)}>{formatRelative(a.createdAt)}{a.editedAt && " · modifiée"}</span>
            </>}
            menu={[
              d.canEdit && { label: "Modifier", icon: "feed", to: `/annonces/${id}/modifier` },
              d.canEdit && { label: d.commentsEnabled ? "Désactiver les commentaires" : "Réactiver les commentaires", icon: "chat", onSelect: () => toggleComments.mutate(!d.commentsEnabled) },
              !!a.editedAt && { label: showHistory ? "Masquer les versions précédentes" : "Voir les versions précédentes", icon: "clock", onSelect: () => setShowHistory((v) => !v) },
              !a.isMine && online && !reported && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
              d.canEdit && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer définitivement cette annonce ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
            ]}
            stats={a.isPinned && a.pinnedUntil ? <span><Icon name="pin" size={15} /> Épinglée en haut du fil jusqu'au {formatDateTime(a.pinnedUntil)}</span> : undefined}
          >
            <h1>{a.title}</h1>
            <div className="detail-alerts">
              {a.status === "Retiree" && <Alert kind="error"><strong>Retirée par l'administration.</strong>{d.removalReason && <> Motif : {d.removalReason}</>}</Alert>}
              {online && a.isExpired && <Alert kind="info">Cette annonce a expiré : elle n'apparaît plus dans le fil.</Alert>}
              {d.canEdit && d.reportCount > 0 && <Alert kind="warning">{d.reportCount} signalement{d.reportCount > 1 ? "s" : ""} transmis à l'administration.</Alert>}
            </div>
            <Markdown source={d.body} />
            {d.attachments.length > 0 && <Attachments id={id} detail={d} />}
            {reported && <p className="s-note"><Icon name="flag" size={14} /> Tu as signalé cette annonce.</p>}
            <ErrorAlert error={remove.error ?? toggleComments.error} />
          </SocialCard>

          {reporting && (
            <ReportBox title="Signaler cette annonce" pending={report.isPending} error={report.error}
              onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />
          )}
          {showHistory && <Revisions id={id} />}
          {online && <Comments id={id} detail={d} />}
        </div>

        <aside className="detail-aside">
          <section className="info-card detail-about" aria-label="À propos de l'annonce">
            <h2>À propos</h2>
            <dl className="info-rows">
              <div><dt>Catégorie</dt><dd>{categoryLabel(a.category)}</dd></div>
              <div><dt>Pour</dt><dd>{a.targets.join(", ")}</dd></div>
              <div><dt>Publiée</dt><dd>{formatDateTime(a.createdAt)}</dd></div>
              {a.editedAt && <div><dt>Modifiée</dt><dd>{formatDateTime(a.editedAt)}</dd></div>}
              {a.isPinned && a.pinnedUntil && <div><dt>Épinglée jusqu'au</dt><dd>{formatDateTime(a.pinnedUntil)}</dd></div>}
              {a.expiresAt && <div><dt>Retirée du fil le</dt><dd>{formatDateTime(a.expiresAt)}</dd></div>}
              {d.attachments.length > 0 && <div><dt>Pièces jointes</dt><dd>{d.attachments.length}</dd></div>}
            </dl>
          </section>
          {d.canModerate && <AdminPanel id={id} detail={d} onChange={refresh} />}
        </aside>
      </div>
    </main>
  );
}

/** Squelette d'une page de détail : carte principale et colonne. */
export function DetailSkeleton() {
  return (
    <div className="detail-layout" role="status" aria-label="Chargement">
      <div className="detail-main"><SkeletonCard media /></div>
      <aside className="detail-aside"><div className="info-card"><Skeleton width="40%" /><Skeleton width="100%" /><Skeleton width="80%" /><Skeleton width="90%" /></div></aside>
    </div>
  );
}

function Revisions({ id }: { id: string }) {
  const revisions = useQuery({
    queryKey: ["announcements", "revisions", id],
    queryFn: () => call(api.GET("/api/announcements/{id}/revisions", { params: { path: { id } } })),
  });
  if (revisions.isPending) return <SkeletonCard />;
  if (revisions.isError) return <ErrorAlert error={revisions.error} />;
  return (
    <section className="info-card">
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
    <section className="file-list" aria-label="Pièces jointes">
      {detail.attachments.map((f) => (
        <div key={f.id}>
          <div className="file-row">
            <span className="i-avatar" style={{ width: 36, height: 36 }}><Icon name="file" size={18} /></span>
            <span className="file-row-main"><strong>{f.name}</strong><span className="muted small">{attachmentLabel(f)}</span></span>
            {f.previewable && (
              <Button variant="secondary" size="small" loading={open.isPending && open.variables === f.id}
                onClick={() => (preview?.fileId === f.id ? setPreview(null) : open.mutate(f.id))}>
                {preview?.fileId === f.id ? "Fermer" : "Aperçu"}
              </Button>
            )}
            <button type="button" className="icon-btn" aria-label={`Télécharger ${f.name}`} disabled={download.isPending && download.variables === f.id}
              onClick={() => download.mutate(f.id)}><Icon name="arrowDown" size={16} /></button>
          </div>
          {preview?.fileId === f.id && (
            <div className="file-preview">
              {preview.kind === "Pdf" ? <iframe src={preview.url} title={`Aperçu : ${f.name}`} /> : <img src={preview.url} alt={`Aperçu : ${f.name}`} />}
            </div>
          )}
        </div>
      ))}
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
  const done = (message: string) => { onChange(); void history.refetch(); setNote(""); toast(message); };
  const removeIt = useMutation({
    mutationFn: () => call(api.POST("/api/announcements/{id}/moderation/remove", { params: { path: { id } }, body: { reason, note } })),
    onSuccess: () => done("Annonce retirée."),
  });
  const dismiss = useMutation({
    mutationFn: () => call(api.POST("/api/announcements/{id}/moderation/dismiss", { params: { path: { id } }, body: { reason: null, note: note || null } })),
    onSuccess: () => done("Signalements classés sans suite."),
  });
  const online = detail.announcement.status === "Visible";
  return (
    <section className="info-card">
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
            <Button size="small" variant="danger" disabled={!note.trim()} loading={removeIt.isPending}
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
  const [reply, setReply] = useState<{ rootId: string; to: string; name: string } | null>(null);
  const [replyBody, setReplyBody] = useState("");
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: key });
    void queryClient.invalidateQueries({ queryKey: ["announcements", "detail", id] });
  };
  const post = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/announcements/{id}/comments", { params: { path: { id } }, body: v })),
    onSuccess: (_, v) => { if (v.parentId) { setReply(null); setReplyBody(""); } else setBody(""); refresh(); },
  });
  const startReply = (rootId: string, c: CommentDto) => { setReply({ rootId, to: c.id, name: c.authorName }); setReplyBody(""); };

  const list = comments.data ?? [];
  return (
    <CommentSection count={list.filter((c) => c.status === "Visible").length}
      composer={detail.canComment
        ? <><CommentComposer value={body} onChange={setBody} onSubmit={() => post.mutate({ body, parentId: null })} pending={post.isPending && !post.variables?.parentId} /><ErrorAlert error={post.error} /></>
        : <p className="cm-closed">L'auteur a désactivé les commentaires sur cette annonce.</p>}
      empty={comments.isPending ? undefined : comments.isError ? <ErrorAlert error={comments.error} /> : detail.canComment ? "Sois le premier à commenter." : null}>
      {comments.isPending
        ? <li><Skeleton width="70%" height={44} radius={14} /></li>
        : buildThreads(list).map(({ root, replies }) => (
          <CommentItem key={root.id} c={root} onChange={refresh} onReply={detail.canComment && root.status === "Visible" ? () => startReply(root.id, root) : undefined}>
            <ReplyList composer={reply?.rootId === root.id
              ? <CommentComposer small autoFocus value={replyBody} onChange={setReplyBody} placeholder={`Répondre à ${reply.name}…`}
                  onSubmit={() => post.mutate({ body: replyBody, parentId: reply.to })} onCancel={() => setReply(null)} pending={post.isPending && !!post.variables?.parentId} />
              : undefined}>
              {replies.length > 0 && replies.map((r) => (
                <CommentItem key={r.id} c={r} reply onChange={refresh} onReply={detail.canComment && r.status === "Visible" ? () => startReply(root.id, r) : undefined} />
              ))}
            </ReplyList>
          </CommentItem>
        ))}
    </CommentSection>
  );
}

function CommentItem({ c, onChange, onReply, reply, children }: { c: CommentDto; onChange: () => void; onReply?: () => void; reply?: boolean; children?: React.ReactNode }) {
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/comments/{id}", { params: { path: { id: c.id } } })),
    onSuccess: () => { onChange(); toast("Commentaire supprimé."); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: ReportReason; comment: string | null }) =>
      call(api.POST("/api/comments/{id}/reports", { params: { path: { id: c.id } }, body: v })),
    onSuccess: () => { setReporting(false); onChange(); toast("Merci, ton signalement a été transmis."); },
  });
  return (
    <CommentBubble author={c.authorName} badge={<RoleBadge role={c.authorRole} />} time={formatRelative(c.createdAt)} body={c.body} onReply={onReply} reply={reply}
      avatarUrl={c.authorAvatarUrl} profile={c.authorHandle ? `/membres/${c.authorHandle}` : null}
      note={c.status === "Masque" ? "Masqué après des signalements : en attente d'un modérateur." : undefined}
      footer={c.reportedByMe ? <span>· Signalé</span> : undefined}
      menu={[
        c.canReport && !c.reportedByMe && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
        c.canDelete && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: c.isMine ? "Supprimer ton commentaire ?" : "Supprimer ce commentaire de ton annonce ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
      ]}>
      {reporting && (
        <ReportBox title="Signaler ce commentaire" pending={report.isPending} error={report.error}
          onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />
      )}
      <ErrorAlert error={remove.error} />
      {children}
    </CommentBubble>
  );
}
