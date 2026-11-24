import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { Link } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { contentReasonLabel, formatRelative } from "../announcements/announcements";
import { ReportBox } from "../announcements/components";
import { buildThreads, CommentBubble, CommentComposer, CommentSection, ReplyList } from "../components/Comments";
import { confirmAction, EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { PersonAvatar } from "../components/Social";
import { Button, ErrorAlert } from "../components/ui";

export type ContentRef = Schemas["ContentRef"];
export type Thread = Schemas["InteractionThread"];
type Comment = Schemas["InteractionComment"];

const key = (c: ContentRef) => `${c.module}:${c.type}:${c.id}`;

/**
 * Fils de commentaires de plusieurs contenus en UN appel (moteur d'interactions) : une page de publications ne fait
 * jamais une requête par publication. Les contenus inaccessibles sont absents de la réponse.
 */
export function useThreads(contents: ContentRef[]) {
  const ids = contents.map(key).sort().join(",");
  return useQuery({
    queryKey: ["interactions", "threads", ids],
    queryFn: async () => {
      const list = contents.length === 0 ? [] : await call(api.POST("/api/interactions/threads", { body: { contents } }));
      return new Map(list.map((t) => [key(t.content), t]));
    },
    enabled: contents.length > 0,
  });
}

/** Motif d'un retrait : texte libre, ou un motif de signalement (code). */
const reasonText = (r: string) => (r in REASON_CODES ? contentReasonLabel(r as NonNullable<Schemas["ReportReason"]>) : r);
const REASON_CODES = { HorsSujet: 1, Doublon: 1, Illisible: 1, ContenuProtege: 1, Inapproprie: 1 };

const ROLE_BADGE: Record<string, string> = { Enseignant: "Enseignant", Delegue: "Délégué", Admin: "Administration" };

/**
 * Section « Commentaires » commune à tous les modules : réponses sur un niveau, signalement (masqué au 3e), suppression,
 * décisions des modérateurs. Les droits viennent du serveur (canComment, canDelete, canReport, canModerate).
 */
export function CommentsSection({ thread, empty = "Aucun commentaire pour l'instant.", closed, compact, onChanged }: {
  thread: Thread; empty?: string; compact?: boolean;
  /** Texte à la place de la zone de saisie quand les commentaires sont fermés. */
  closed?: string;
  /** Après un ajout, une suppression ou une décision (compteur du contenu à relire). */
  onChanged?: () => void;
}) {
  const queryClient = useQueryClient();
  const [text, setText] = useState("");
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [reply, setReply] = useState("");
  const [reporting, setReporting] = useState<string | null>(null);
  const [removing, setRemoving] = useState<string | null>(null);
  const refresh = () => { void queryClient.invalidateQueries({ queryKey: ["interactions"] }); onChanged?.(); };
  const send = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/interactions/comments", { body: { content: thread.content, ...v } })),
    onSuccess: (_, v) => { if (v.parentId) { setReply(""); setReplyTo(null); } else setText(""); refresh(); },
  });
  const remove = useMutation({
    mutationFn: (id: string) => call(api.DELETE("/api/interactions/comments/{id}", { params: { path: { id } } })),
    onSuccess: refresh,
  });
  const report = useMutation({
    mutationFn: (v: { id: string; reason: NonNullable<Schemas["ReportReason"]>; comment: string | null }) =>
      call(api.POST("/api/interactions/comments/{id}/reports", { params: { path: { id: v.id } }, body: { reason: v.reason, comment: v.comment } })),
    onSuccess: () => { setReporting(null); toast("Merci, ton signalement a été transmis."); refresh(); },
  });
  const decide = useMutation({
    mutationFn: (v: { id: string; decision: "remove" | "restore" | "dismiss"; reason?: NonNullable<Schemas["ReportReason"]>; note?: string | null }) =>
      call(api.POST("/api/interactions/comments/{id}/moderation/{decision}", {
        params: { path: { id: v.id, decision: v.decision } }, body: { reason: v.reason ?? null, note: v.note ?? null },
      })),
    onSuccess: (_, v) => { if (v.decision === "remove") { setRemoving(null); toast("Commentaire retiré : son auteur voit le motif."); } refresh(); },
  });

  const bubble = (c: Comment, isReply: boolean, rootId: string) => (
    <CommentBubble key={c.id} author={c.author.name} reply={isReply} time={formatRelative(c.createdAt)}
      avatarUrl={c.author.avatarUrl} profile={c.author.handle ? `/membres/${c.author.handle}` : null}
      badge={ROLE_BADGE[c.author.role] ? <span className="badge badge-primary">{ROLE_BADGE[c.author.role]}</span> : undefined}
      body={c.body ?? (c.deletedBy === "Moderation"
        ? `Retiré par la modération${c.removalReason ? ` : ${reasonText(c.removalReason)}` : "."}`
        : "Commentaire masqué après des signalements.")}
      note={c.status === "Masque" && c.body ? (c.canModerate ? `Masqué après ${c.reportCount} signalements (visible par les modérateurs).` : "Masqué après des signalements : en attente de modération.") : undefined}
      footer={c.reportedByMe ? <span>· Signalé</span> : undefined}
      onReply={thread.canComment && c.status === "Visible" ? () => { setReplyTo(rootId); setReply(isReply ? `@${c.author.name} ` : ""); } : undefined}
      menu={[
        c.canReport && { label: "Signaler", icon: "flag", onSelect: () => setReporting(c.id) },
        c.canModerate && c.status === "Masque" && { label: "Rétablir", icon: "check", onSelect: () => decide.mutate({ id: c.id, decision: "restore" }) },
        c.canModerate && c.status === "Visible" && c.reportCount > 0 && { label: "Rejeter les signalements", icon: "check", onSelect: () => decide.mutate({ id: c.id, decision: "dismiss" }) },
        c.canModerate && !c.isMine && c.status !== "Supprime" && { label: "Retirer (motif)", icon: "trash", danger: true, onSelect: () => setRemoving(c.id) },
        c.canDelete && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer ce commentaire ?", danger: true }).then((ok) => { if (ok) remove.mutate(c.id); }) },
      ]} />
  );

  const threads = buildThreads(thread.comments);
  const list = threads.map(({ root, replies }) => (
    <li key={root.id} className="cm-thread">
      <ul className="cm-list">{bubble(root, false, root.id)}</ul>
      <ReplyList composer={replyTo === root.id ? (
        <CommentComposer small autoFocus value={reply} onChange={setReply} pending={send.isPending} placeholder={`Répondre à ${root.author.name}…`}
          onCancel={() => setReplyTo(null)} onSubmit={() => send.mutate({ body: reply, parentId: root.id })} />
      ) : undefined}>
        {replies.length > 0 ? replies.map((r) => bubble(r, true, root.id)) : undefined}
      </ReplyList>
    </li>
  ));
  const composer = thread.canComment
    ? <CommentComposer value={text} onChange={setText} pending={send.isPending && !replyTo} onSubmit={() => send.mutate({ body: text, parentId: null })} />
    : closed ? <p className="cm-empty">{closed}</p> : undefined;

  return (
    <>
      {compact ? (
        <div className="cm-compact">
          {threads.length > 0 && <ul className="cm-list">{list}</ul>}
          {composer}
        </div>
      ) : (
        <CommentSection count={thread.count} composer={composer} empty={thread.canComment || !closed ? empty : undefined}>{list}</CommentSection>
      )}
      <ErrorAlert error={send.error ?? remove.error ?? decide.error} />
      {reporting && <ReportBox title="Signaler ce commentaire" pending={report.isPending} error={report.error}
        onSubmit={(reason, comment) => report.mutate({ id: reporting, reason, comment })} onCancel={() => setReporting(null)} />}
      {removing && <ReportBox title="Retirer ce commentaire (motif visible par son auteur, action tracée)" pending={decide.isPending} error={decide.error}
        onSubmit={(reason, note) => decide.mutate({ id: removing, decision: "remove", reason, note })} onCancel={() => setRemoving(null)} />}
    </>
  );
}

/**
 * File des commentaires masqués ou signalés d'un module (réservée à ceux qui les modèrent) : retirer avec motif,
 * rétablir un commentaire masqué ou rejeter ses signalements. Chaque décision est tracée par le moteur.
 */
export function CommentQueue({ module, scope, linkTo, actions }: {
  module: string;
  /** Regroupement du module (club, groupe…) : seulement ses commentaires. */
  scope?: string;
  linkTo: (content: ContentRef) => string | null;
  /** Actions propres au module (ex. « Transmettre à l'administration »). */
  actions?: (item: Schemas["CommentQueueItem"]) => ReactNode;
}) {
  const queryClient = useQueryClient();
  const queue = useQuery({
    queryKey: ["interactions", "queue", module, scope ?? ""],
    queryFn: () => call(api.GET("/api/interactions/comments/queue", { params: { query: { module, scope } } })),
    retry: false,
  });
  if (queue.isPending) return <SkeletonRows count={2} />;
  if (queue.isError) return <ErrorAlert error={queue.error} />;
  if (queue.data.length === 0) return <EmptyState icon="check" title="Aucun commentaire à modérer">Aucun commentaire masqué ni signalé.</EmptyState>;
  return (
    <div className="res-list">
      {queue.data.map((i) => <QueueComment key={i.comment.id} item={i} link={linkTo(i.content)} extra={actions?.(i)}
        onDone={() => void queryClient.invalidateQueries({ queryKey: ["interactions"] })} />)}
    </div>
  );
}

function QueueComment({ item, link, extra, onDone }: { item: Schemas["CommentQueueItem"]; link: string | null; extra?: ReactNode; onDone: () => void }) {
  const [note, setNote] = useState("");
  const c = item.comment;
  const decide = useMutation({
    mutationFn: (decision: "remove" | "restore" | "dismiss") =>
      call(api.POST("/api/interactions/comments/{id}/moderation/{decision}", { params: { path: { id: c.id, decision } }, body: { reason: null, note: note.trim() || null } })),
    onSuccess: (_, d) => { toast(d === "remove" ? "Commentaire retiré." : d === "restore" ? "Commentaire rétabli." : "Signalements rejetés."); onDone(); },
  });
  const count = Object.values(item.reasons).reduce((a, b) => a + b, 0);
  const masked = c.status === "Masque";
  return (
    <article className="mod-item mod-card">
      <p className="ann-line">
        <span className="badge">Commentaire</span>
        {item.priority && <span className="tag">Transmis</span>}
        <span>{masked ? "Masqué automatiquement" : "Signalé"}</span>
        {item.contentLabel && <><span aria-hidden>·</span><span>{item.contentLabel}</span></>}
        <span aria-hidden>·</span><span>{formatRelative(c.createdAt)}</span>
        {link && <Link to={link} className="small">Ouvrir</Link>}
      </p>
      <p className="comment-head">
        <PersonAvatar name={c.author.name} url={c.author.avatarUrl} size={28} />
        {c.author.handle ? <Link to={`/membres/${c.author.handle}`}><strong>{c.author.name}</strong></Link> : <strong>{c.author.name}</strong>}
      </p>
      {c.body && <p className="comment-body">{c.body}</p>}
      <div className="mod-report">
        <p className="mod-reasons">
          <strong><Icon name="flag" size={15} /> {count} signalement{count > 1 ? "s" : ""}</strong>
          {Object.keys(item.reasons).map((r) => <span key={r} className="badge">{contentReasonLabel(r as NonNullable<Schemas["ReportReason"]>)}</span>)}
        </p>
        {item.reportComments.length > 0 && <ul className="mod-comments">{item.reportComments.map((t, i) => <li key={i}>« {t} »</li>)}</ul>}
      </div>
      <div className="mod-actions">
        <input aria-label="Motif (obligatoire pour retirer)" placeholder="Motif (obligatoire pour retirer)" maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
        <Button size="small" disabled={!note.trim()} loading={decide.isPending && decide.variables === "remove"} onClick={() => decide.mutate("remove")}>Retirer</Button>
        {masked
          ? <Button size="small" variant="secondary" loading={decide.isPending && decide.variables === "restore"} onClick={() => decide.mutate("restore")}>Rétablir</Button>
          : <Button size="small" variant="secondary" loading={decide.isPending && decide.variables === "dismiss"} onClick={() => decide.mutate("dismiss")}>Rejeter les signalements</Button>}
        {extra}
      </div>
      <ErrorAlert error={decide.error} />
    </article>
  );
}
