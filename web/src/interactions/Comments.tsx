import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { api, call, type Schemas } from "../api/client";
import { formatRelative } from "../announcements/announcements";
import { ReportBox } from "../announcements/components";
import { buildThreads, CommentBubble, CommentComposer, CommentSection, ReplyList } from "../components/Comments";
import { confirmAction, toast } from "../components/Feedback";
import { ErrorAlert } from "../components/ui";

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

const ROLE_BADGE: Record<string, string> = { Enseignant: "Enseignant", Delegue: "Délégué", Admin: "Administration" };

/**
 * Section « Commentaires » commune à tous les modules : réponses sur un niveau, signalement (masqué au 3e), suppression,
 * décisions des modérateurs. Les droits viennent du serveur (canComment, canDelete, canReport, canModerate).
 */
export function CommentsSection({ thread, empty = "Aucun commentaire pour l'instant.", compact }: { thread: Thread; empty?: string; compact?: boolean }) {
  const queryClient = useQueryClient();
  const [text, setText] = useState("");
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [reply, setReply] = useState("");
  const [reporting, setReporting] = useState<string | null>(null);
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["interactions"] });
  const send = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/interactions/comments", { body: { content: thread.content, ...v } })),
    onSuccess: (_, v) => { if (v.parentId) { setReply(""); setReplyTo(null); } else setText(""); refresh(); },
  });
  const remove = useMutation({
    mutationFn: (id: string) => call(api.DELETE("/api/interactions/comments/{id}", { params: { path: { id } } })),
    onSuccess: refresh,
  });
  const report = useMutation({
    mutationFn: (v: { id: string; reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/interactions/comments/{id}/reports", { params: { path: { id: v.id } }, body: { reason: v.reason, comment: v.comment } })),
    onSuccess: () => { setReporting(null); toast("Merci, ton signalement a été transmis."); refresh(); },
  });
  const decide = useMutation({
    mutationFn: (v: { id: string; decision: "remove" | "restore" | "dismiss" }) =>
      call(api.POST("/api/interactions/comments/{id}/moderation/{decision}", { params: { path: { id: v.id, decision: v.decision } }, body: { reason: null, note: null } })),
    onSuccess: refresh,
  });

  const bubble = (c: Comment, isReply: boolean, rootId: string) => (
    <CommentBubble key={c.id} author={c.author.name} reply={isReply} time={formatRelative(c.createdAt)}
      avatarUrl={c.author.avatarUrl} profile={c.author.handle ? `/membres/${c.author.handle}` : null}
      badge={ROLE_BADGE[c.author.role] ? <span className="badge badge-primary">{ROLE_BADGE[c.author.role]}</span> : undefined}
      body={c.body ?? "Commentaire masqué après des signalements."}
      note={c.status === "Masque" && c.body ? (c.canModerate ? `Masqué après ${c.reportCount} signalements (visible par les modérateurs).` : "Masqué après des signalements : en attente de modération.") : undefined}
      footer={c.reportedByMe ? <span>· Signalé</span> : undefined}
      onReply={thread.canComment && c.status === "Visible" ? () => { setReplyTo(rootId); setReply(isReply ? `@${c.author.name} ` : ""); } : undefined}
      menu={[
        c.canReport && { label: "Signaler", icon: "flag", onSelect: () => setReporting(c.id) },
        c.canModerate && c.status === "Masque" && { label: "Rétablir", icon: "check", onSelect: () => decide.mutate({ id: c.id, decision: "restore" }) },
        c.canModerate && c.status === "Visible" && c.reportCount > 0 && { label: "Rejeter les signalements", icon: "check", onSelect: () => decide.mutate({ id: c.id, decision: "dismiss" }) },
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
    : undefined;

  return (
    <>
      {compact ? (
        <div className="cm-compact">
          {threads.length > 0 && <ul className="cm-list">{list}</ul>}
          {composer}
        </div>
      ) : (
        <CommentSection count={thread.count} composer={composer} empty={empty}>{list}</CommentSection>
      )}
      <ErrorAlert error={send.error ?? remove.error ?? decide.error} />
      {reporting && <ReportBox title="Signaler ce commentaire" pending={report.isPending} error={report.error}
        onSubmit={(reason, comment) => report.mutate({ id: reporting, reason, comment })} onCancel={() => setReporting(null)} />}
    </>
  );
}
