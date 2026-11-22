import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { NetworkModerationQueue } from "../network/AdminNetwork";
import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { useMe } from "../auth/useMe";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert } from "../components/ui";
import { formatDateTime } from "../format";
import { ResourceModerationQueue } from "../resources/ManagePages";
import { CommunityPlatformQueue } from "../pages/admin/AdminCommunitiesPage";
import { contentReasonLabel, type ReportedComment, type ReportReason } from "./announcements";
import { AnnouncementCard } from "./components";
import { EmptyState, SkeletonRows } from "../components/Feedback";
import { BackLink } from "../components/Social";

/** Mes annonces : en ligne, expirées ou retirées. */
export function MyAnnouncementsPage() {
  const mine = useQuery({ queryKey: ["announcements", "mine"], queryFn: () => call(api.GET("/api/announcements/mine")), retry: false });
  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <BackLink to="/">Fil</BackLink>
          <h1>Mes annonces</h1>
        </div>
        <Link className="btn" to="/annonces/nouvelle"><Icon name="plus" size={18} /> Publier</Link>
      </header>
      {mine.isPending ? <SkeletonRows count={3} /> : mine.isError ? <ErrorAlert error={mine.error} /> : mine.data.length === 0 ? (
        <p className="feed-empty">Tu n'as encore publié aucune annonce.</p>
      ) : (
        <div className="feed-list">{mine.data.map((a) => <AnnouncementCard key={a.id} a={a} showStatus />)}</div>
      )}
    </main>
  );
}

/** Annonces expirées qui me concernent : sorties du fil, toujours consultables. */
export function ExpiredAnnouncementsPage() {
  const expired = useQuery({ queryKey: ["announcements", "expired"], queryFn: () => call(api.GET("/api/announcements/expired")), retry: false });
  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <BackLink to="/">Fil</BackLink>
          <h1>Annonces expirées</h1>
          <p className="muted">Elles n'apparaissent plus dans le fil, mais restent consultables.</p>
        </div>
      </header>
      {expired.isPending ? <SkeletonRows count={3} /> : expired.isError ? <ErrorAlert error={expired.error} /> : expired.data.length === 0 ? (
        <p className="feed-empty">Aucune annonce expirée.</p>
      ) : (
        <div className="feed-list">{expired.data.map((a) => <AnnouncementCard key={a.id} a={a} showStatus />)}</div>
      )}
    </main>
  );
}

type Tab = "ressources" | "commentaires" | "annonces" | "clubs" | "reseau";

/** Modération : ressources et commentaires (délégués : leur filière et leur niveau ; admin : tout), annonces (admin). */
export function ModerationPage() {
  const user = useMe();
  const isAdmin = user.role === "Admin";
  const [params, setParams] = useSearchParams();
  const requested = (params.get("onglet") as Tab | null) ?? "ressources";
  const tab: Tab = (requested === "annonces" || requested === "clubs" || requested === "reseau") && !isAdmin ? "ressources" : requested;
  const tabs: [Tab, string][] = [["ressources", "Ressources"], ["commentaires", "Commentaires"],
    ...(isAdmin ? [["annonces", "Annonces"], ["clubs", "Clubs & groupes"], ["reseau", "Réseau"]] as [Tab, string][] : [])];

  return (
    <main className="page page-wide-md">
      <header className="res-head">
        <div>
          <h1>Modération</h1>
          <p className="muted">
            {isAdmin ? "Tout ce qui a été signalé dans la fac." : "Ce qui a été signalé dans ta filière et ton niveau."} Chaque action est tracée : qui, quand, pourquoi.
          </p>
        </div>
      </header>
      <div className="tabs" role="group" aria-label="Contenus à modérer">
        {tabs.map(([key, label]) => (
          <button key={key} type="button" aria-pressed={tab === key} onClick={() => setParams({ onglet: key }, { replace: true })}>{label}</button>
        ))}
      </div>
      {tab === "ressources" && <ResourceModerationQueue />}
      {tab === "commentaires" && <CommentQueue />}
      {tab === "annonces" && <AnnouncementQueue />}
      {tab === "clubs" && <CommunityPlatformQueue />}
      {tab === "reseau" && <NetworkModerationQueue />}
    </main>
  );
}

function Reasons({ count, reasons, comments }: { count: number; reasons: Record<string, number>; comments: string[] }) {
  return (
    <div className="mod-report">
      <p className="mod-reasons">
        <strong><Icon name="flag" size={15} /> {count} signalement{count > 1 ? "s" : ""}</strong>
        {Object.entries(reasons).map(([reason, n]) => <span key={reason} className="badge">{contentReasonLabel(reason as ReportReason)} · {n}</span>)}
      </p>
      {comments.length > 0 && <ul className="mod-comments">{comments.map((c, i) => <li key={i}>« {c} »</li>)}</ul>}
    </div>
  );
}

/** Commentaires masqués (3 signalements) ou signalés : retirer (explication obligatoire) ou remettre en ligne. */
function CommentQueue() {
  const queryClient = useQueryClient();
  const queue = useQuery({ queryKey: ["moderation", "comments"], queryFn: () => call(api.GET("/api/moderation/comments")), retry: false });
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["moderation", "comments"] });
  if (queue.isPending) return <SkeletonRows count={3} />;
  if (queue.isError) return <ErrorAlert error={queue.error} />;
  if (queue.data.length === 0) return <EmptyState icon="check" title="Rien à modérer">Aucun commentaire signalé pour l'instant.</EmptyState>;
  return (
    <div className="res-list">
      {queue.data.map((c) => <CommentModerationItem key={c.commentId} item={c} onDone={refresh} />)}
    </div>
  );
}

function CommentModerationItem({ item, onDone }: { item: ReportedComment; onDone: () => void }) {
  const [note, setNote] = useState("");
  const removeIt = useMutation({
    mutationFn: () => call(api.POST("/api/comments/{id}/moderation/remove", { params: { path: { id: item.commentId } }, body: { reason: topReason(item.reasons), note } })),
    onSuccess: onDone,
  });
  const restore = useMutation({
    mutationFn: () => call(api.POST("/api/comments/{id}/moderation/restore", { params: { path: { id: item.commentId } }, body: { reason: null, note: note || null } })),
    onSuccess: onDone,
  });
  return (
    <article className="mod-item mod-card">
      <p className="ann-line">
        <span>{item.status === "Masque" ? "Masqué automatiquement" : "Signalé"}</span><span aria-hidden>·</span>
        <Link to={`/annonces/${item.announcementId}`}>{item.announcementTitle}</Link>
      </p>
      <p className="comment-head"><strong>{item.authorName}</strong>
        <span className="muted small">{item.authorProgram ? `${item.authorProgram} ${item.authorLevel}` : ""} · {formatDateTime(item.createdAt)}</span>
      </p>
      <p className="comment-body">{item.body}</p>
      <Reasons count={item.reportCount} reasons={item.reasons} comments={item.comments} />
      <div className="mod-actions">
        <input aria-label="Explication (obligatoire pour retirer)" placeholder="Explication (obligatoire pour retirer)" maxLength={500}
          value={note} onChange={(e) => setNote(e.target.value)} />
        <Button size="small" disabled={!note.trim()} loading={removeIt.isPending} onClick={() => removeIt.mutate()}>Retirer</Button>
        <Button size="small" variant="secondary" loading={restore.isPending} onClick={() => restore.mutate()}>Remettre en ligne</Button>
      </div>
      <ErrorAlert error={removeIt.error ?? restore.error} />
    </article>
  );
}

/** Annonces signalées (pas de masquage automatique) : l'admin les ouvre pour retirer ou classer. */
function AnnouncementQueue() {
  const queue = useQuery({ queryKey: ["moderation", "announcements"], queryFn: () => call(api.GET("/api/moderation/announcements")), retry: false });
  if (queue.isPending) return <SkeletonRows count={3} />;
  if (queue.isError) return <ErrorAlert error={queue.error} />;
  if (queue.data.length === 0) return <EmptyState icon="check" title="Rien à modérer">Aucune annonce signalée.</EmptyState>;
  return (
    <div className="res-list">
      {queue.data.map((q) => (
        <div key={q.announcement.id} className="mod-item">
          <AnnouncementCard a={q.announcement} />
          <Reasons count={q.reportCount} reasons={q.reasons} comments={q.comments} />
        </div>
      ))}
    </div>
  );
}

const topReason = (reasons: Record<string, number>): ReportReason | null =>
  (Object.entries(reasons).sort((a, b) => b[1] - a[1])[0]?.[0] as ReportReason | undefined) ?? null;
