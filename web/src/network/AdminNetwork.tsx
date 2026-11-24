import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { formatRelative } from "../announcements/announcements";
import { contentReasonLabel } from "../announcements/announcements";
import { EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Modal } from "../components/Modal";
import { PersonAvatar } from "../components/Social";
import { Button, ErrorAlert } from "../components/ui";
import { CommentQueue } from "../interactions/Comments";
import { formatDate, formatDateTime } from "../format";
import { postPath, profilePath } from "./network";

type Item = Schemas["NetworkReportedItem"];

const TARGET_LABELS: Record<string, string> = {
  Publication: "Publication", Comment: "Commentaire", Profil: "Profil", Photo: "Photo de profil", Banniere: "Bannière", Compte: "Compte",
};
const ACTION_LABELS: Record<string, string> = {
  MasquageAutomatique: "Masquage automatique", Retrait: "Retrait", Retablissement: "Remise en ligne", Suppression: "Suppression",
  SignalementsRejetes: "Signalements classés", SuspensionPublication: "Publication suspendue", FinSuspension: "Fin de suspension",
};

/** Modération du réseau : publications, profils, photos et bannières signalés ; commentaires (moteur d'interactions) ; journal. */
export function NetworkModerationQueue() {
  const queryClient = useQueryClient();
  const queue = useQuery({ queryKey: ["moderation", "network"], queryFn: () => call(api.GET("/api/moderation/network")), retry: false });
  const log = useQuery({ queryKey: ["moderation", "network", "log"], queryFn: () => call(api.GET("/api/moderation/network/log")), retry: false });
  const refresh = () => void queryClient.invalidateQueries({ queryKey: ["moderation", "network"] });
  return (
    <div className="stack">
      {queue.isPending ? <SkeletonRows count={3} /> : queue.isError ? <ErrorAlert error={queue.error} />
        : queue.data.length === 0 ? <EmptyState icon="check" title="Rien à modérer">Aucun contenu du réseau signalé.</EmptyState>
          : <div className="res-list">{queue.data.map((i) => <QueueItem key={`${i.targetType}-${i.targetId}`} item={i} onDone={refresh} />)}</div>}
      <section>
        <h2 className="feed-section-title">Commentaires</h2>
        <CommentQueue module="Network" linkTo={(c) => (c.type === "Publication" ? `${postPath(c.id)}#commentaires` : null)} />
      </section>
      {log.data && log.data.length > 0 && (
        <section>
          <h2 className="feed-section-title">Journal</h2>
          <ul className="row-list">
            {log.data.slice(0, 30).map((l, i) => (
              <li key={`${l.createdAt}-${i}`} className="row-item">
                <div className="row-main">
                  <p className="row-title"><strong>{ACTION_LABELS[l.action] ?? l.action}</strong><span className="badge">{TARGET_LABELS[l.targetType] ?? l.targetType}</span></p>
                  <p className="row-sub">{l.person ? `${l.person.name} · ` : ""}par {l.actorName} · {formatDateTime(l.createdAt)}{l.note ? ` · « ${l.note} »` : ""}</p>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

function QueueItem({ item, onDone }: { item: Item; onDone: () => void }) {
  const [note, setNote] = useState("");
  const path = { params: { path: { type: item.targetType, id: item.targetId } }, body: { reason: note.trim() || null } };
  const remove = useMutation({ mutationFn: () => call(api.POST("/api/moderation/network/{type}/{id}/remove", path)), onSuccess: () => { toast("Contenu retiré."); onDone(); } });
  const restore = useMutation({ mutationFn: () => call(api.POST("/api/moderation/network/{type}/{id}/restore", path)), onSuccess: () => { toast("Signalements traités."); onDone(); } });
  const masked = item.state === "Masquee" || item.state === "Masque";
  const profile = profilePath(item.person.handle);
  const link = item.postId ? postPath(item.postId) : profile;
  return (
    <article className="mod-item mod-card">
      <p className="ann-line">
        <span className="badge">{TARGET_LABELS[item.targetType]}</span>
        <span>{masked ? "Masqué automatiquement" : item.state === "Retiree" || item.state === "Retire" ? "Déjà retiré" : "Signalé"}</span>
        <span aria-hidden>·</span><span>{formatRelative(item.lastReportAt)}</span>
        {link && <Link to={link} className="small">Ouvrir</Link>}
      </p>
      <p className="comment-head">
        <PersonAvatar name={item.person.name} url={item.person.avatarUrl} size={28} />
        {profile ? <Link to={profile}><strong>{item.person.name}</strong></Link> : <strong>{item.person.name}</strong>}
        <span className="muted small">{item.person.classLabel ?? ""}</span>
      </p>
      {item.preview && <p className="comment-body">{item.preview}</p>}
      {item.imageUrl && <img className={`net-mod-image${item.targetType === "Photo" ? " is-round" : ""}`} src={item.imageUrl} alt="" />}
      <div className="mod-report">
        <p className="mod-reasons">
          <strong><Icon name="flag" size={15} /> {item.reportCount} signalement{item.reportCount > 1 ? "s" : ""}</strong>
          {item.reasons.map((r) => <span key={r} className="badge">{contentReasonLabel(r as NonNullable<Schemas["ReportReason"]>)}</span>)}
        </p>
        {item.comments.length > 0 && <ul className="mod-comments">{item.comments.map((c, i) => <li key={i}>« {c} »</li>)}</ul>}
      </div>
      <div className="mod-actions">
        <input aria-label="Motif (obligatoire pour retirer)" placeholder="Motif (obligatoire pour retirer)" maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
        <Button size="small" disabled={!note.trim()} loading={remove.isPending} onClick={() => remove.mutate()}>
          {item.targetType === "Photo" ? "Retirer la photo" : item.targetType === "Banniere" ? "Retirer la bannière" : item.targetType === "Profil" ? "Effacer bio et liens" : "Retirer"}
        </Button>
        <Button size="small" variant="secondary" loading={restore.isPending} onClick={() => restore.mutate()}>{masked ? "Remettre en ligne" : "Classer sans suite"}</Button>
      </div>
      <ErrorAlert error={remove.error ?? restore.error} />
    </article>
  );
}

/** Suspensions de publication en cours (badge dans la liste des comptes). */
export function usePostingSuspensions() {
  return useQuery({ queryKey: ["admin", "posting-suspensions"], queryFn: () => call(api.GET("/api/admin/network/suspensions")), retry: false });
}

/** Suspendre la publication d'un compte : 24 h, 7 jours, 30 jours ou une date, avec motif (lecture conservée). */
export function PostingSuspensionModal({ userId, name, onClose }: { userId: string; name: string; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [duration, setDuration] = useState<"1" | "7" | "30" | "date">("7");
  const [date, setDate] = useState("");
  const [reason, setReason] = useState("");
  const until = duration === "date" ? (date ? new Date(`${date}T23:59:00+01:00`) : null) : new Date(Date.now() + Number(duration) * 86_400_000);
  const save = useMutation({
    mutationFn: () => call(api.POST("/api/admin/users/{userId}/posting-suspension", { params: { path: { userId } }, body: { until: until!.toISOString(), reason } })),
    onSuccess: () => { toast(`Publication suspendue pour ${name}.`); void queryClient.invalidateQueries({ queryKey: ["admin", "posting-suspensions"] }); onClose(); },
  });
  return (
    <Modal title={`Suspendre la publication de ${name}`} onClose={onClose}
      footer={<><Button variant="secondary" onClick={onClose}>Annuler</Button><Button disabled={!until || !reason.trim()} loading={save.isPending} onClick={() => save.mutate()}>Suspendre</Button></>}>
      <div className="form">
        <p className="muted small">Le compte garde l'accès en lecture : il ne peut plus publier ni commenter jusqu'à la date choisie. Action tracée.</p>
        <div className="segmented" role="radiogroup" aria-label="Durée">
          {([["1", "24 h"], ["7", "7 jours"], ["30", "30 jours"], ["date", "Jusqu'au…"]] as const).map(([k, l]) => (
            <button key={k} type="button" role="radio" aria-checked={duration === k} onClick={() => setDuration(k)}>{l}</button>
          ))}
        </div>
        {duration === "date" && <label className="field"><span>Jusqu'au</span><input type="date" value={date} min={new Date().toISOString().slice(0, 10)} onChange={(e) => setDate(e.target.value)} /></label>}
        {until && <p className="small">Fin : <strong>{formatDate(until.toISOString())}</strong></p>}
        <label className="field"><span>Motif (montré au compte)</span><textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} /></label>
        <ErrorAlert error={save.error} />
      </div>
    </Modal>
  );
}

export function useLiftSuspension(name: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (userId: string) => call(api.DELETE("/api/admin/users/{userId}/posting-suspension", { params: { path: { userId } } })),
    onSuccess: () => { toast(`${name} peut de nouveau publier.`); void queryClient.invalidateQueries({ queryKey: ["admin", "posting-suspensions"] }); },
  });
}
