import "./network.css";
import { useMuteToggle } from "../notifications/notifications";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { Markdown, ReportBox } from "../announcements/components";
import { formatRelative } from "../announcements/announcements";
import { Images, VideoBlock } from "../communities/components";
import { buildThreads, CommentBubble, CommentComposer, CommentSection, ReplyList } from "../components/Comments";
import { confirmAction, EmptyState, Skeleton, SkeletonFeed, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Modal } from "../components/Modal";
import { BackLink, PersonAvatar, SocialAction, SocialCard } from "../components/Social";
import { Alert, Button, ErrorAlert } from "../components/ui";
import { roleLabels } from "../format";
import {
  plural, postPath, profilePath, rememberedVisibility, rememberVisibility, uploadNetworkImage, useMyProfile,
  VISIBILITIES, visibilityLabel, type NetworkAuthor, type NetworkComment, type NetworkPost, type NetworkVisibility, type PersonCard,
} from "./network";

/** Nom cliquable (profil) ; compte bloqué ou introuvable : texte simple. */
export function PersonName({ person, className }: { person: { name: string; handle?: string | null }; className?: string }) {
  const to = profilePath(person.handle);
  return to ? <Link to={to} className={className}>{person.name}</Link> : <span className={className}>{person.name}</span>;
}

/** Avatar cliquable (profil). */
export function PersonLinkAvatar({ person, size = 40 }: { person: { name: string; handle?: string | null; avatarUrl?: string | null }; size?: number }) {
  const to = profilePath(person.handle);
  const avatar = <PersonAvatar name={person.name} url={person.avatarUrl} size={size} />;
  return to ? <Link to={to} tabIndex={-1} aria-hidden>{avatar}</Link> : avatar;
}

/** « Enseignant » / « LEEA · 1re année » sous un nom. */
export const personMeta = (p: { role: string; classLabel?: string | null }) =>
  p.role === "Enseignant" ? "Enseignant" : p.role === "Admin" ? "Administration" : p.classLabel ?? roleLabels[p.role as Schemas["UserRole"]] ?? "";

/** Badge Enseignant (profils, auteurs). */
export function TeacherBadge({ role }: { role: string }) {
  return role === "Enseignant" ? <span className="badge net-teacher"><Icon name="book" size={12} /> Enseignant</span> : null;
}

const vidVideo = (v: NonNullable<NetworkPost["video"]>): Schemas["FeedPostVideo"] => ({
  source: v.source, ref: v.ref, url: null,
  thumbnailUrl: v.source === "YouTube" ? `https://i.ytimg.com/vi/${v.ref}/hqdefault.jpg` : null, durationSeconds: null,
});

/**
 * Publication personnelle (fil, profil, page de la publication) : auteur (photo, nom, filière), visibilité,
 * texte, images, vidéo ; « J'aime » (liste des personnes), « Commenter » ; menu ⋯ selon les droits.
 */
export function NetworkPostCard({ post, onChanged, detail }: { post: NetworkPost; onChanged?: (p: NetworkPost | null) => void; detail?: boolean }) {
  const queryClient = useQueryClient();
  const mute = useMuteToggle(`post:${post.id}`, `Publication « ${post.body.slice(0, 40)}${post.body.length > 40 ? "…" : ""} »`);
  const [p, setState] = useState(post);
  useEffect(() => setState(post), [post]);
  const [editing, setEditing] = useState(false);
  const [reporting, setReporting] = useState(false);
  const [likesOpen, setLikesOpen] = useState(false);
  const update = (next: NetworkPost | null) => { if (next) setState(next); onChanged?.(next); };
  const refresh = () => { void queryClient.invalidateQueries({ queryKey: ["feed"] }); void queryClient.invalidateQueries({ queryKey: ["network", "posts"] }); };

  const like = useMutation({
    mutationFn: (liked: boolean) => liked
      ? call(api.PUT("/api/network/posts/{id}/like", { params: { path: { id: p.id } } }))
      : call(api.DELETE("/api/network/posts/{id}/like", { params: { path: { id: p.id } } })),
    onMutate: (liked) => setState({ ...p, likedByMe: liked, likeCount: p.likeCount + (liked ? 1 : -1) }),
    onSuccess: (r) => setState((s) => ({ ...s, likeCount: r.likeCount, likedByMe: r.likedByMe })),
    onError: () => setState(p),
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/network/posts/{id}", { params: { path: { id: p.id } } })),
    onSuccess: () => { toast("Publication supprimée."); update(null); refresh(); },
  });
  const comments = useMutation({
    mutationFn: (enabled: boolean) => call(api.PUT("/api/network/posts/{id}/comments-enabled", { params: { path: { id: p.id } }, body: { enabled } })),
    onSuccess: (r) => { update(r); toast(r.commentsEnabled ? "Commentaires activés." : "Commentaires désactivés."); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/network/posts/{id}/reports", { params: { path: { id: p.id } }, body: v })),
    onSuccess: () => { setReporting(false); setState({ ...p, reportedByMe: true }); toast("Merci, ton signalement a été transmis."); },
  });
  const block = useBlock(p.author, () => { update(null); refresh(); });

  const author = p.author;
  const stats = [
    p.likeCount > 0 && <button key="l" type="button" className="net-likes-btn" onClick={() => setLikesOpen(true)}><span className="net-like-dot" aria-hidden><Icon name="like" size={11} /></span> {p.likeCount}</button>,
    p.commentCount > 0 && <Link key="c" to={`${postPath(p.id)}#commentaires`}>{plural(p.commentCount, "commentaire")}</Link>,
  ].filter(Boolean);

  return (
    <>
      <SocialCard className="net-post"
        avatar={<PersonLinkAvatar person={author} />}
        title={<><PersonName person={author} /> <TeacherBadge role={author.role} /></>}
        subtitle={<>
          {personMeta(author) && <span>{personMeta(author)}</span>}
          <span>{detail ? formatRelative(p.createdAt) : <Link to={postPath(p.id)} className="net-time">{formatRelative(p.createdAt)}</Link>}{p.editedAt && " · modifiée"}</span>
          <span className="net-visibility" title={visibilityLabel(p.visibility)}>
            <Icon name={p.visibility === "Fsm" ? "users" : "user"} size={13} /> {visibilityLabel(p.visibility)}
          </span>
        </>}
        aside={p.isNew ? <span className="new-badge">Nouveau</span> : undefined}
        menu={[
          p.isMine && { label: "Modifier", icon: "file", onSelect: () => setEditing(true) },
          p.isMine && { label: p.commentsEnabled ? "Désactiver les commentaires" : "Activer les commentaires", icon: "chat", onSelect: () => comments.mutate(!p.commentsEnabled) },
          mute.item,
          !p.isMine && !p.reportedByMe && { label: "Signaler", icon: "flag", onSelect: () => setReporting(true) },
          !p.isMine && !!author.handle && { label: `Bloquer ${author.name}`, icon: "x", danger: true, onSelect: () => block() },
          p.isMine && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer cette publication ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
        ]}
        stats={stats.length > 0 ? stats : undefined}
        actions={<>
          <SocialAction icon="like" active={p.likedByMe} disabled={like.isPending || p.status !== "Visible"} onClick={() => like.mutate(!p.likedByMe)}>
            J'aime
          </SocialAction>
          {p.commentsEnabled
            ? <SocialAction icon="chat" to={`${postPath(p.id)}#commentaires`}>Commenter</SocialAction>
            : <SocialAction icon="chat" disabled>Commentaires fermés</SocialAction>}
        </>}
      >
        {p.status === "Masquee" && <Alert kind="warning">Masquée après des signalements : visible seulement par toi et l'administration, en attente de modération.</Alert>}
        {p.body && <div className="p-body"><Markdown source={p.body} /></div>}
        {p.images.length > 0 && <div className="s-media"><Images images={p.images.map((i) => ({ id: i.id, url: i.url, width: i.width, height: i.height }))} /></div>}
        {p.video && <div className="s-media"><VideoBlock video={vidVideo(p.video)} /></div>}
        {p.reportedByMe && <p className="s-note"><Icon name="flag" size={14} /> Signalement transmis.</p>}
        {reporting && <ReportBox title="Signaler cette publication" pending={report.isPending} error={report.error}
          onSubmit={(reason, comment) => report.mutate({ reason, comment })} onCancel={() => setReporting(false)} />}
        <ErrorAlert error={like.error ?? remove.error ?? comments.error} />
      </SocialCard>
      {likesOpen && <LikesModal postId={p.id} onClose={() => setLikesOpen(false)} />}
      {editing && <PostEditor post={p} onClose={() => setEditing(false)} onSaved={(r) => { setEditing(false); update(r); refresh(); }} />}
    </>
  );
}

/** Bloquer une personne (confirmation, puis le contenu disparaît). */
export function useBlock(person: { userId: string; name: string }, onDone?: () => void) {
  const queryClient = useQueryClient();
  const block = useMutation({
    mutationFn: () => call(api.PUT("/api/blocks/{userId}", { params: { path: { userId: person.userId } } })),
    onSuccess: () => {
      toast(`${person.name} est bloqué·e.`);
      void queryClient.invalidateQueries({ queryKey: ["network"] });
      void queryClient.invalidateQueries({ queryKey: ["feed"] });
      onDone?.();
    },
    onError: () => toast("Le blocage n'a pas abouti. Réessaie."),
  });
  return () => void confirmAction({
    title: `Bloquer ${person.name} ?`,
    message: "Vous ne verrez plus vos profils, publications et commentaires respectifs. La connexion est supprimée et aucune demande ne sera possible. Tu peux débloquer à tout moment dans Paramètres.",
    danger: true,
  }).then((ok) => { if (ok) block.mutate(); });
}

/** Liste des personnes qui aiment la publication. */
function LikesModal({ postId, onClose }: { postId: string; onClose: () => void }) {
  const likes = useQuery({ queryKey: ["network", "likes", postId], queryFn: () => call(api.GET("/api/network/posts/{id}/likes", { params: { path: { id: postId } } })) });
  return (
    <Modal title="J'aime" onClose={onClose}>
      {likes.isPending ? <Skeleton height={48} /> : likes.isError ? <ErrorAlert error={likes.error} /> : <PeopleRows people={likes.data} empty="Personne pour l'instant." />}
    </Modal>
  );
}

/** Liste de personnes (photo, nom, filière), chaque ligne menant au profil. */
export function PeopleRows({ people, empty, actions }: { people: PersonCard[]; empty?: ReactNode; actions?: (p: PersonCard) => ReactNode }) {
  if (people.length === 0) return <p className="muted small">{empty}</p>;
  return (
    <ul className="net-people">
      {people.map((p) => (
        <li key={p.userId}>
          <PersonLinkAvatar person={p} size={44} />
          <span className="net-people-main">
            <PersonName person={p} className="net-people-name" />
            <span className="muted small">{personMeta(p)}</span>
          </span>
          {actions?.(p)}
        </li>
      ))}
    </ul>
  );
}

// ======================= Rédaction =======================

/** Zone « Quoi de neuf, Yasmine ? » en haut du fil : ouvre la fenêtre de rédaction. */
export function NetworkComposerPrompt() {
  const user = useCurrentUser();
  const me = useMyProfile();
  const [open, setOpen] = useState(false);
  const queryClient = useQueryClient();
  return (
    <>
      <div className="publish-prompt net-prompt">
        <PersonAvatar name={`${user.firstName} ${user.lastName}`} url={me.data?.avatarSmallUrl} size={40} />
        <button type="button" className="publish-input" onClick={() => setOpen(true)}>Quoi de neuf, {user.firstName} ?</button>
        <button type="button" className="icon-btn net-prompt-photo" aria-label="Publier des photos" onClick={() => setOpen(true)}><Icon name="camera" size={20} /></button>
      </div>
      {open && <PostEditor onClose={() => setOpen(false)} onSaved={() => {
        setOpen(false);
        toast("Publication en ligne.");
        void queryClient.invalidateQueries({ queryKey: ["feed"] });
        void queryClient.invalidateQueries({ queryKey: ["network", "posts"] });
      }} />}
    </>
  );
}

type Draft = { id: string; url: string };

/** Fenêtre de rédaction (nouvelle publication ou modification) : texte, 10 images, lien vidéo, visibilité. */
export function PostEditor({ post, onClose, onSaved }: { post?: NetworkPost; onClose: () => void; onSaved: (p: NetworkPost) => void }) {
  const user = useCurrentUser();
  const me = useMyProfile();
  const [body, setBody] = useState(post?.body ?? "");
  const [images, setImages] = useState<Draft[]>(post?.images.map((i) => ({ id: i.id, url: i.url })) ?? []);
  const [link, setLink] = useState(post?.video ? (post.video.source === "YouTube" ? `https://youtu.be/${post.video.ref}` : post.video.ref) : "");
  const [showLink, setShowLink] = useState(!!post?.video);
  const [visibility, setVisibility] = useState<NetworkVisibility>(post?.visibility ?? rememberedVisibility());
  const [progress, setProgress] = useState<number | null>(null);
  const [uploadError, setUploadError] = useState<unknown>(null);
  const input = useRef<HTMLInputElement>(null);

  const save = useMutation({
    mutationFn: () => {
      const payload = { body, visibility, imageIds: images.map((i) => i.id), videoUrl: link.trim() || null };
      return post
        ? call(api.PUT("/api/network/posts/{id}", { params: { path: { id: post.id } }, body: payload }))
        : call(api.POST("/api/network/posts", { body: payload }));
    },
    onSuccess: (r) => { if (!post) rememberVisibility(visibility); onSaved(r); },
  });

  const addImages = async (files: FileList | null) => {
    if (!files) return;
    setUploadError(null);
    try {
      for (const f of Array.from(files).slice(0, 10 - images.length)) {
        setProgress(0);
        const r = await uploadNetworkImage(f, setProgress);
        setImages((list) => [...list, { id: r.id, url: r.url }]);
      }
    } catch (e) { setUploadError(e); } finally { setProgress(null); if (input.current) input.current.value = ""; }
  };

  const busy = progress !== null;
  const can = (body.trim() || images.length > 0 || link.trim()) && !busy && !save.isPending;
  return (
    <Modal title={post ? "Modifier la publication" : "Créer une publication"} onClose={onClose}
      footer={<>
        <Button variant="secondary" onClick={onClose}>Annuler</Button>
        <Button disabled={!can} loading={save.isPending} onClick={() => save.mutate()}>{post ? "Enregistrer" : "Publier"}</Button>
      </>}>
      <div className="net-editor">
        <div className="net-editor-who">
          <PersonAvatar name={`${user.firstName} ${user.lastName}`} url={me.data?.avatarSmallUrl} size={44} />
          <div>
            <strong>{user.firstName} {user.lastName}</strong>
            <div className="segmented net-visibility-pick" role="radiogroup" aria-label="Qui peut voir ?">
              {VISIBILITIES.map(([key, label, hint]) => (
                <button key={key} type="button" role="radio" aria-checked={visibility === key} title={hint} onClick={() => setVisibility(key)}>
                  <Icon name={key === "Fsm" ? "users" : "user"} size={14} /> {label}
                </button>
              ))}
            </div>
          </div>
        </div>
        <textarea className="net-editor-text" rows={5} maxLength={3000} autoFocus value={body} onChange={(e) => setBody(e.target.value)}
          placeholder={`Quoi de neuf, ${user.firstName} ? (**gras**, listes, liens)`} aria-label="Texte de la publication" />
        {body.length > 2500 && <p className="muted small net-editor-count">{body.length} / 3000</p>}

        {images.length > 0 && (
          <ul className="composer-images">
            {images.map((img) => (
              <li key={img.id}><img src={img.url} alt="" />
                <button type="button" className="icon-btn" aria-label="Retirer l'image" onClick={() => setImages(images.filter((x) => x.id !== img.id))}><Icon name="x" size={14} /></button>
              </li>
            ))}
          </ul>
        )}
        {busy && <div className="upload-progress" aria-label="Envoi en cours"><span style={{ width: `${Math.round(progress! * 100)}%` }} /></div>}
        {showLink && (
          <label className="field">
            <span>Lien YouTube ou Facebook</span>
            <input type="url" inputMode="url" value={link} onChange={(e) => setLink(e.target.value)} placeholder="https://youtu.be/…" />
            <span className="hint">Le lecteur ne se charge qu'au clic. Pas d'envoi de vidéo ici.</span>
          </label>
        )}

        <div className="net-editor-tools" role="group" aria-label="Ajouter">
          <span className="muted small">Ajouter</span>
          <button type="button" className="icon-btn" disabled={images.length >= 10 || busy} aria-label="Ajouter des images (10 au plus)" title="Images (10 au plus)"
            onClick={() => input.current?.click()}><Icon name="camera" size={20} /></button>
          <button type="button" className="icon-btn" aria-pressed={showLink} aria-label="Ajouter un lien vidéo" title="Lien vidéo"
            onClick={() => setShowLink(!showLink)}><Icon name="play" size={20} /></button>
          <input ref={input} type="file" accept="image/jpeg,image/png" multiple hidden onChange={(e) => void addImages(e.target.files)} />
          <span className="muted small net-editor-limit">{images.length}/10 images</span>
        </div>
        <ErrorAlert error={uploadError ?? save.error} />
      </div>
    </Modal>
  );
}

// ======================= Commentaires =======================

export function NetworkComments({ post }: { post: NetworkPost }) {
  const queryClient = useQueryClient();
  const key = ["network", "comments", post.id];
  const comments = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/network/posts/{id}/comments", { params: { path: { id: post.id } } })) });
  const [body, setBody] = useState("");
  const [reply, setReply] = useState<{ rootId: string; to: string; name: string } | null>(null);
  const [replyBody, setReplyBody] = useState("");
  const refresh = () => { void queryClient.invalidateQueries({ queryKey: key }); void queryClient.invalidateQueries({ queryKey: ["network", "posts", post.id] }); };
  const send = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/network/posts/{id}/comments", { params: { path: { id: post.id } }, body: v })),
    onSuccess: (_, v) => { if (v.parentId) { setReply(null); setReplyBody(""); } else setBody(""); refresh(); },
  });
  const startReply = (rootId: string, c: NetworkComment) => { setReply({ rootId, to: rootId, name: c.author.name }); setReplyBody(""); };
  const list = comments.data ?? [];
  const open = post.commentsEnabled && post.status === "Visible";
  return (
    <CommentSection count={list.filter((c) => c.status === "Visible").length}
      composer={open
        ? <><CommentComposer value={body} onChange={setBody} onSubmit={() => send.mutate({ body, parentId: null })} pending={send.isPending && !send.variables?.parentId} /><ErrorAlert error={send.error} /></>
        : <p className="cm-empty">{post.commentsEnabled ? "Cette publication n'accepte pas de commentaires pour l'instant." : "L'auteur a désactivé les commentaires."}</p>}
      empty={comments.isPending ? undefined : comments.isError ? <ErrorAlert error={comments.error} /> : open ? "Sois le premier à commenter." : undefined}>
      {comments.isPending
        ? <li><Skeleton width="70%" height={44} radius={14} /></li>
        : buildThreads(list).map(({ root, replies }) => (
          <NetworkCommentRow key={root.id} c={root} onChange={refresh} onReply={open && root.status === "Visible" ? () => startReply(root.id, root) : undefined}>
            <ReplyList composer={reply?.rootId === root.id
              ? <CommentComposer small autoFocus value={replyBody} onChange={setReplyBody} placeholder={`Répondre à ${reply.name}…`}
                  onSubmit={() => send.mutate({ body: replyBody, parentId: reply.to })} onCancel={() => setReply(null)} pending={send.isPending && !!send.variables?.parentId} />
              : undefined}>
              {replies.length > 0 && replies.map((r) => <NetworkCommentRow key={r.id} c={r} reply onChange={refresh} onReply={open && r.status === "Visible" ? () => startReply(root.id, r) : undefined} />)}
            </ReplyList>
          </NetworkCommentRow>
        ))}
    </CommentSection>
  );
}

function NetworkCommentRow({ c, onChange, onReply, reply, children }: { c: NetworkComment; onChange: () => void; onReply?: () => void; reply?: boolean; children?: ReactNode }) {
  const [reporting, setReporting] = useState(false);
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/network/comments/{id}", { params: { path: { id: c.id } } })),
    onSuccess: () => { onChange(); toast("Commentaire supprimé."); },
  });
  const report = useMutation({
    mutationFn: (v: { reason: Schemas["ReportReason"]; comment: string | null }) =>
      call(api.POST("/api/network/comments/{id}/reports", { params: { path: { id: c.id } }, body: v })),
    onSuccess: () => { setReporting(false); onChange(); toast("Merci, ton signalement a été transmis."); },
  });
  const a: NetworkAuthor = c.author;
  return (
    <CommentBubble author={a.name} badge={<TeacherBadge role={a.role} />} time={formatRelative(c.createdAt)} body={c.body} onReply={onReply} reply={reply}
      avatarUrl={a.avatarUrl} profile={profilePath(a.handle)}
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

/** Page d'une publication personnelle (lien « Commenter », notifications futures). */
export function NetworkPostPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const post = useQuery({ queryKey: ["network", "posts", id], queryFn: () => call(api.GET("/api/network/posts/{id}", { params: { path: { id } } })), retry: false });
  return (
    <main className="page page-post">
      <BackLink to="/?type=Reseau">Fil du réseau</BackLink>
      {post.isPending ? <SkeletonFeed label="Chargement de la publication" count={1} />
        : post.isError ? <EmptyState icon="feed" title="Publication introuvable">Elle a peut-être été supprimée, ou elle n'est visible que par les connexions de son auteur.</EmptyState>
          : (
            <div className="stack">
              <NetworkPostCard post={post.data} detail onChanged={(p) => { if (!p) navigate("/?type=Reseau", { replace: true }); }} />
              <NetworkComments post={post.data} />
            </div>
          )}
    </main>
  );
}
