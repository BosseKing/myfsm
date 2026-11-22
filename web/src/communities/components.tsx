import "../resources/resources.css";
import { useMuteToggle } from "../notifications/notifications";
import "../announcements/announcements.css";
import "./communities.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRef, useState, type ReactNode } from "react";
import { Link } from "react-router";
import { api, call } from "../api/client";
import { formatRelative } from "../announcements/announcements";
import { Markdown, ReportBox } from "../announcements/components";
import { Icon } from "../components/Icon";
import type { MenuItem } from "../components/Menu";
import { PersonAvatar, SocialAction, SocialCard } from "../components/Social";
import { buildThreads, CommentBubble, CommentComposer, CommentSection, ReplyList } from "../components/Comments";
import { Skeleton, toast } from "../components/Feedback";
import type { Schemas } from "../api/client";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { formatDateTime } from "../format";
import {
  categoryLabel, communityPath, followerCount, initials, memberCount, uploadPostImage, uploadVideo, videoDuration,
  type CommunityDetail, type CommunitySummary, type FeedPost, type PostDto,
} from "./communities";
import { confirmAction } from "../components/Feedback";

/** Logo du club / image du groupe, ou initiales sur fond neutre. */
export function CommunityAvatar({ name, url, size = 48 }: { name: string; url?: string | null; size?: number }) {
  return url
    ? <img className="c-avatar" src={url} alt="" width={size} height={size} style={{ width: size, height: size }} />
    : <span className="c-avatar c-avatar-text" style={{ width: size, height: size, fontSize: size * 0.36 }} aria-hidden>{initials(name)}</span>;
}

/** Carte d'annuaire : logo, nom, catégorie (texte gris), description, compteurs ; ma place toujours en haut à droite. */
export function CommunityCard({ c }: { c: CommunitySummary }) {
  const mine = c.myMembership === "Confirme" ? "Membre" : c.myRole !== "Aucun" ? "Équipe" : c.iFollow ? "Abonné" : c.myMembership === "Invite" ? "Invité" : null;
  return (
    <Link to={communityPath(c)} className="c-card">
      <CommunityAvatar name={c.name} url={c.imageUrl} size={56} />
      <span className="c-card-main">
        <strong>{c.name}</strong>
        <span className="c-card-line">
          {c.kind === "Club" ? categoryLabel(c.category) : c.visibility === "Secret" ? "Groupe secret" : "Groupe"}
          {c.status === "EnAttente" && <> · en attente de validation</>}
        </span>
        <span className="c-card-desc">{c.shortDescription}</span>
        <span className="c-card-meta">
          <span>{c.kind === "Club" && <>{followerCount(c.followerCount)} · </>}{memberCount(c.memberCount)}</span>
          {mine && <span className="role-badge">{mine}</span>}
        </span>
      </span>
    </Link>
  );
}

/** Rangée compacte « Mes clubs » / « Mes groupes » : logo et nom, défile horizontalement. */
export function CommunityStrip({ items }: { items: CommunitySummary[] }) {
  return (
    <ul className="c-strip">
      {items.map((c) => (
        <li key={c.id}>
          <Link to={communityPath(c)}>
            <CommunityAvatar name={c.name} url={c.imageUrl} size={56} />
            <span>{c.name}</span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

/** Vidéo : vignette d'abord ; le lecteur (youtube-nocookie, Facebook) ne se charge qu'au clic. */
export function VideoBlock({ video }: { video: NonNullable<FeedPost["video"]> }) {
  const [playing, setPlaying] = useState(false);
  if (video.source === "Fichier") {
    return (
      <div className="p-video">
        <video controls preload="none" poster={video.thumbnailUrl ?? undefined} src={video.url ?? undefined} playsInline />
      </div>
    );
  }

  if (playing) {
    const src = video.source === "YouTube"
      ? `https://www.youtube-nocookie.com/embed/${encodeURIComponent(video.ref ?? "")}?autoplay=1&rel=0`
      : `https://www.facebook.com/plugins/video.php?href=${encodeURIComponent(video.ref ?? "")}&show_text=false&autoplay=true`;
    return (
      <div className="p-video p-embed">
        <iframe src={src} title={`Vidéo ${video.source}`} allow="autoplay; encrypted-media; picture-in-picture; fullscreen" allowFullScreen
          referrerPolicy="strict-origin-when-cross-origin" />
      </div>
    );
  }

  return (
    <button type="button" className="p-video p-video-cover" onClick={() => setPlaying(true)} aria-label={`Lire la vidéo ${video.source}`}>
      {video.thumbnailUrl ? <img src={video.thumbnailUrl} alt="" loading="lazy" /> : <span className="p-video-fb">Vidéo Facebook</span>}
      <span className="p-play" aria-hidden><Icon name="play" size={28} /></span>
      <span className="p-video-src">{video.source} · lecture au clic</span>
    </button>
  );
}

export function Images({ images }: { images: FeedPost["images"] }) {
  const [open, setOpen] = useState<number | null>(null);
  if (images.length === 0) return null;
  const shown = images.slice(0, 4);
  return (
    <>
      <div className={`p-images p-images-${Math.min(images.length, 4)}`}>
        {shown.map((img, i) => (
          <button key={img.id} type="button" onClick={() => setOpen(i)} aria-label={`Agrandir l'image ${i + 1}`}>
            <img src={img.url} alt="" loading="lazy" />
            {i === 3 && images.length > 4 && <span className="p-more">+{images.length - 4}</span>}
          </button>
        ))}
      </div>
      {open !== null && (
        <div className="lightbox" role="dialog" aria-label="Image" onClick={() => setOpen(null)}>
          <img src={images[open]!.url} alt="" />
          {images.length > 1 && (
            <div className="lightbox-nav" onClick={(e) => e.stopPropagation()}>
              <button type="button" className="icon-btn" aria-label="Précédente" onClick={() => setOpen((open + images.length - 1) % images.length)}><Icon name="chevronLeft" /></button>
              <span>{open + 1} / {images.length}</span>
              <button type="button" className="icon-btn" aria-label="Suivante" onClick={() => setOpen((open + 1) % images.length)}><Icon name="chevronRight" /></button>
            </div>
          )}
        </div>
      )}
    </>
  );
}

/** Événement : date, heure, lieu (le bouton « Ça m'intéresse » est dans la barre d'actions de la carte). */
function EventInfo({ event }: { event: NonNullable<FeedPost["event"]> }) {
  const date = new Date(event.startsAt);
  return (
    <div className="p-event">
      <span className="p-event-date" aria-hidden>
        <strong>{date.toLocaleDateString("fr-FR", { day: "numeric" })}</strong>
        <span>{date.toLocaleDateString("fr-FR", { month: "short" })}</span>
      </span>
      <span className="p-event-main">
        <strong>{date.toLocaleDateString("fr-FR", { weekday: "long", day: "numeric", month: "long" })} à {date.toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" })}</strong>
        {event.place && <span className="muted small"><Icon name="pin" size={14} /> {event.place}</span>}
      </span>
    </div>
  );
}

function useInterest(post: FeedPost, onChange?: (p: PostDto) => void) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => post.event?.interestedByMe
      ? call(api.DELETE("/api/posts/{id}/interest", { params: { path: { id: post.id } } }))
      : call(api.PUT("/api/posts/{id}/interest", { params: { path: { id: post.id } } })),
    onSuccess: (p) => { onChange?.(p); void queryClient.invalidateQueries({ queryKey: ["feed"] }); void queryClient.invalidateQueries({ queryKey: ["posts"] }); },
  });
}

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? "s" : ""}`;

/**
 * Publication au format unique du fil : club ou groupe (ou auteur) en en-tête, texte, événement, médias en pleine
 * largeur, compteurs, puis « Ça m'intéresse » (événement) et « Commenter ». Signaler / Supprimer : menu ⋯.
 */
export function PostCard({ dto, post, showCommunity = true, onChange, menu, extra }: {
  dto?: PostDto; post: FeedPost; showCommunity?: boolean; onChange?: (p: PostDto) => void;
  menu?: (MenuItem | false | null | undefined)[]; extra?: ReactNode;
}) {
  const status = dto?.status;
  const interest = useInterest(post, onChange);
  const path = communityPath({ kind: post.communityKind, slug: post.communitySlug });
  const to = `/publications/${post.id}`;
  const event = post.event;
  const stats = [
    event && event.interestedCount > 0 && <span key="i">{plural(event.interestedCount, "intéressé")}</span>,
    post.commentCount > 0 && <span key="c">{plural(post.commentCount, "commentaire")}</span>,
  ].filter(Boolean);
  return (
    <SocialCard
      avatar={showCommunity
        ? <Link to={path} aria-hidden tabIndex={-1}><CommunityAvatar name={post.communityName} url={post.communityImageUrl} size={40} /></Link>
        : <PersonAvatar name={post.authorName} />}
      title={showCommunity ? <Link to={path}>{post.communityName}</Link> : post.authorName}
      subtitle={<>
        {showCommunity && <span>{post.authorName}</span>}
        <span>{formatRelative(post.createdAt)}{post.editedAt && " · modifiée"}</span>
        {post.kind === "Evenement" && <span>Événement</span>}
      </>}
      aside={post.isNew ? <span className="new-badge">Nouveau</span> : undefined}
      menu={menu}
      stats={stats.length > 0 ? stats : undefined}
      actions={<>
        {event && (
          <SocialAction icon="sparkle" active={event.interestedByMe} disabled={interest.isPending} onClick={() => interest.mutate()}>
            {event.interestedByMe ? "Intéressé" : "Ça m'intéresse"}
          </SocialAction>
        )}
        <SocialAction icon="chat" to={`${to}#commentaires`}>Commenter</SocialAction>
      </>}
    >
      {status === "EnTraitement" && <Alert kind="info">Vidéo en cours de traitement : la publication sera visible dès qu'elle est prête.</Alert>}
      {status === "Echec" && <Alert kind="error">La vidéo n'a pas pu être traitée{dto?.processingError ? ` : ${dto.processingError}` : ""}. Supprime cette publication et renvoie la vidéo.</Alert>}
      {status === "Masquee" && <Alert kind="warning">Masquée après des signalements : en attente de modération.</Alert>}
      {post.body && <div className="p-body"><Markdown source={post.body} /></div>}
      {event && <EventInfo event={event} />}
      {post.images.length > 0 && <div className="s-media"><Images images={post.images} /></div>}
      {post.video && <div className="s-media"><VideoBlock video={post.video} /></div>}
      <ErrorAlert error={interest.error} />
      {extra}
    </SocialCard>
  );
}

/** Publication avec ses actions (menu ⋯ : supprimer, signaler) — page du club, page de la publication. */
export function PostItem({ dto, showCommunity = true, onChange, onDeleted }: {
  dto: PostDto; showCommunity?: boolean; onChange?: () => void; onDeleted?: () => void;
}) {
  const queryClient = useQueryClient();
  const mute = useMuteToggle(`cpost:${dto.post.id}`, `${dto.post.communityName} · ` + `Publication « ${dto.post.body.slice(0, 40)}${dto.post.body.length > 40 ? "…" : ""} »`);
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/posts/{id}", { params: { path: { id: dto.post.id } } })),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ["posts"] }); void queryClient.invalidateQueries({ queryKey: ["feed"] }); (onDeleted ?? onChange)?.(); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/posts/{id}/reports", { params: { path: { id: dto.post.id } }, body: v })),
    onSuccess: () => { setReporting(false); void queryClient.invalidateQueries({ queryKey: ["posts"] }); toast("Merci, ton signalement a été transmis."); },
  });
  const reported = dto.reportedByMe || report.isSuccess;
  return (
    <PostCard dto={dto} post={dto.post} showCommunity={showCommunity} onChange={onChange}
      menu={[
        dto.status === "Visible" && mute.item,
        dto.canReport && !reported && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
        dto.canDelete && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => { void confirmAction({ title: "Supprimer cette publication ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }); } },
      ]}
      extra={<>
        {reported && <p className="s-note"><Icon name="flag" size={14} /> Signalement transmis.</p>}
        {reporting && <ReportBox title="Signaler cette publication" pending={report.isPending} error={report.error}
          onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />}
        <ErrorAlert error={remove.error} />
      </>} />
  );
}

/** Rédiger une publication : texte, images (10), lien vidéo, vidéo envoyée (clubs), événement (clubs). */
export function PostComposer({ community, onPublished }: { community: CommunityDetail; onPublished: () => void }) {
  const c = community.community;
  const isClub = c.kind === "Club";
  const [body, setBody] = useState("");
  const [images, setImages] = useState<{ id: string; url: string }[]>([]);
  const [link, setLink] = useState("");
  const [video, setVideo] = useState<{ id: string; name: string } | null>(null);
  const [event, setEvent] = useState(false);
  const [eventDate, setEventDate] = useState("");
  const [eventTime, setEventTime] = useState("18:00");
  const [place, setPlace] = useState("");
  const [progress, setProgress] = useState<number | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [open, setOpen] = useState(false);
  const imageInput = useRef<HTMLInputElement>(null);
  const videoInput = useRef<HTMLInputElement>(null);

  const reset = () => { setBody(""); setImages([]); setLink(""); setVideo(null); setEvent(false); setEventDate(""); setPlace(""); setOpen(false); };
  const publish = useMutation({
    mutationFn: () => call(api.POST("/api/communities/{id}/posts", {
      params: { path: { id: c.id } },
      body: {
        body, imageIds: images.map((i) => i.id), videoId: video?.id ?? null, videoLink: link.trim() || null,
        kind: event ? "Evenement" : "Texte",
        eventStartsAt: event && eventDate ? `${eventDate}T${eventTime}:00+01:00` : null,
        eventPlace: event ? place || null : null,
      },
    })),
    onSuccess: () => { reset(); onPublished(); },
  });

  const addImages = async (files: FileList | null) => {
    if (!files) return;
    setError(null);
    try {
      for (const f of Array.from(files).slice(0, 10 - images.length)) {
        setProgress(0);
        const r = await uploadPostImage(c.id, f, setProgress);
        setImages((list) => [...list, { id: r.imageId, url: r.url }]);
      }
    } catch (e) { setError(e); } finally { setProgress(null); if (imageInput.current) imageInput.current.value = ""; }
  };
  const addVideo = async (file: File | undefined) => {
    if (!file) return;
    setError(null);
    const duration = await videoDuration(file);
    if (duration !== null && duration > 121) { setError(new Error("Vidéo trop longue : 2 minutes au maximum.")); return; }
    if (file.size > 200 * 1024 * 1024) { setError(new Error("Vidéo trop lourde : 200 Mo au maximum.")); return; }
    try {
      setProgress(0);
      const r = await uploadVideo(c.id, file, setProgress);
      setVideo({ id: r.videoId, name: file.name });
      setLink("");
    } catch (e) { setError(e); } finally { setProgress(null); if (videoInput.current) videoInput.current.value = ""; }
  };

  if (!open) {
    return (
      <button type="button" className="composer-open" onClick={() => setOpen(true)}>
        <CommunityAvatar name={c.name} url={c.imageUrl} size={36} />
        <span>{isClub ? "Publier au nom du club…" : "Écrire dans le groupe…"}</span>
      </button>
    );
  }

  const busy = progress !== null;
  const canPublish = (body.trim() || images.length || video || link.trim()) && (!event || eventDate) && !busy;
  return (
    <form className="card form composer" onSubmit={(e) => { e.preventDefault(); if (canPublish) publish.mutate(); }}>
      <label className="field">
        <span className="sr-only">Texte</span>
        <textarea rows={4} maxLength={5000} value={body} autoFocus placeholder="Quoi de neuf ? (**gras**, listes, liens)" onChange={(e) => setBody(e.target.value)} />
      </label>

      {images.length > 0 && (
        <ul className="composer-images">
          {images.map((img) => (
            <li key={img.id}><img src={img.url} alt="" />
              <button type="button" className="icon-btn" aria-label="Retirer l'image" onClick={() => setImages(images.filter((x) => x.id !== img.id))}><Icon name="x" size={14} /></button>
            </li>
          ))}
        </ul>
      )}
      {video && <p className="composer-file"><Icon name="file" size={16} /> {video.name} · sera recompressée après la publication <button type="button" className="btn-link small" onClick={() => setVideo(null)}>Retirer</button></p>}
      {busy && <div className="upload-progress" aria-label="Envoi en cours"><span style={{ width: `${Math.round(progress! * 100)}%` }} /></div>}

      {!video && (
        <label className="field">
          <span className="small">Lien vidéo YouTube ou Facebook (facultatif)</span>
          <input type="url" inputMode="url" value={link} placeholder="https://youtu.be/…" onChange={(e) => setLink(e.target.value)} />
        </label>
      )}

      {isClub && (
        <label className="check">
          <input type="checkbox" checked={event} onChange={(e) => setEvent(e.target.checked)} />
          <span><strong>Événement</strong> : date, heure, lieu et bouton « Ça m'intéresse »</span>
        </label>
      )}
      {event && (
        <div className="row">
          <label className="field"><span className="small">Date</span><input type="date" required value={eventDate} onChange={(e) => setEventDate(e.target.value)} /></label>
          <label className="field"><span className="small">Heure</span><input type="time" required value={eventTime} onChange={(e) => setEventTime(e.target.value)} /></label>
          <label className="field"><span className="small">Lieu</span><input maxLength={160} value={place} placeholder="Amphi A, foyer…" onChange={(e) => setPlace(e.target.value)} /></label>
        </div>
      )}

      <ErrorAlert error={error ?? publish.error} />
      <div className="composer-bar">
        <input ref={imageInput} type="file" accept="image/*" multiple hidden onChange={(e) => void addImages(e.target.files)} />
        <Button type="button" variant="secondary" size="small" disabled={busy || images.length >= 10} onClick={() => imageInput.current?.click()}>
          <Icon name="camera" size={16} /> Images ({images.length}/10)
        </Button>
        {community.canUploadVideo && !video && (
          <>
            <input ref={videoInput} type="file" accept="video/*" hidden onChange={(e) => void addVideo(e.target.files?.[0])} />
            <Button type="button" variant="secondary" size="small" disabled={busy || !!link.trim()} onClick={() => videoInput.current?.click()}>
              <Icon name="play" size={16} /> Vidéo
            </Button>
          </>
        )}
        <span className="composer-spacer" />
        <Button type="button" variant="secondary" size="small" onClick={reset}>Annuler</Button>
        <Button type="submit" size="small" disabled={!canPublish} loading={publish.isPending}>Publier</Button>
      </div>
      {community.canUploadVideo && <p className="hint">Vidéo : 2 minutes et 200 Mo au maximum, recompressée sur le serveur (quelques minutes).</p>}
    </form>
  );
}

/** Commentaires d'une publication (même présentation que les annonces : saisie en haut, bulles, menu ⋯). */
export function PostComments({ postId }: { postId: string }) {
  const queryClient = useQueryClient();
  const key = ["posts", "comments", postId];
  const comments = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/posts/{id}/comments", { params: { path: { id: postId } } })) });
  const [body, setBody] = useState("");
  const [reply, setReply] = useState<{ rootId: string; to: string; name: string } | null>(null);
  const [replyBody, setReplyBody] = useState("");
  const refresh = () => { void queryClient.invalidateQueries({ queryKey: key }); void queryClient.invalidateQueries({ queryKey: ["posts", "detail", postId] }); };
  const post = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/posts/{id}/comments", { params: { path: { id: postId } }, body: v })),
    onSuccess: (_, v) => { if (v.parentId) { setReply(null); setReplyBody(""); } else setBody(""); refresh(); },
  });
  const startReply = (rootId: string, c: Schemas["PostCommentDto"]) => { setReply({ rootId, to: c.id, name: c.authorName }); setReplyBody(""); };
  const list = comments.data ?? [];
  return (
    <CommentSection count={list.filter((c) => c.status === "Visible").length}
      composer={<><CommentComposer value={body} onChange={setBody} onSubmit={() => post.mutate({ body, parentId: null })} pending={post.isPending && !post.variables?.parentId} /><ErrorAlert error={post.error} /></>}
      empty={comments.isPending ? undefined : comments.isError ? <ErrorAlert error={comments.error} /> : "Sois le premier à commenter."}>
      {comments.isPending
        ? <li><Skeleton width="70%" height={44} radius={14} /></li>
        : buildThreads(list).map(({ root, replies }) => (
          <CommentRow key={root.id} c={root} onChange={refresh} onReply={root.status === "Visible" ? () => startReply(root.id, root) : undefined}>
            <ReplyList composer={reply?.rootId === root.id
              ? <CommentComposer small autoFocus value={replyBody} onChange={setReplyBody} placeholder={`Répondre à ${reply.name}…`}
                  onSubmit={() => post.mutate({ body: replyBody, parentId: reply.to })} onCancel={() => setReply(null)} pending={post.isPending && !!post.variables?.parentId} />
              : undefined}>
              {replies.length > 0 && replies.map((r) => <CommentRow key={r.id} c={r} reply onChange={refresh} onReply={r.status === "Visible" ? () => startReply(root.id, r) : undefined} />)}
            </ReplyList>
          </CommentRow>
        ))}
    </CommentSection>
  );
}

function CommentRow({ c, onChange, onReply, reply, children }: { c: Schemas["PostCommentDto"]; onChange: () => void; onReply?: () => void; reply?: boolean; children?: ReactNode }) {
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/post-comments/{id}", { params: { path: { id: c.id } } })),
    onSuccess: () => { onChange(); toast("Commentaire supprimé."); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/post-comments/{id}/reports", { params: { path: { id: c.id } }, body: v })),
    onSuccess: () => { setReporting(false); onChange(); toast("Merci, ton signalement a été transmis."); },
  });
  return (
    <CommentBubble author={c.authorName} time={formatRelative(c.createdAt)} body={c.body} onReply={onReply} reply={reply}
      avatarUrl={c.authorAvatarUrl} profile={c.authorHandle ? `/membres/${c.authorHandle}` : null}
      note={c.status === "Masque" ? "Masqué après des signalements : en attente de modération." : undefined}
      footer={c.reportedByMe ? <span>· Signalé</span> : undefined}
      menu={[
        c.canReport && !c.reportedByMe && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
        c.canDelete && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer ce commentaire ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
      ]}>
      {reporting && <ReportBox title="Signaler ce commentaire" pending={report.isPending} error={report.error}
        onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />}
      <ErrorAlert error={remove.error} />
      {children}
    </CommentBubble>
  );
}

export const formatEventDate = (iso: string) => formatDateTime(iso);
