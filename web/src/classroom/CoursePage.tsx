import "./classroom.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { api, call, refreshSession, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { sessionStore, useCurrentUser } from "../auth/session";
import { Markdown } from "../announcements/components";
import { formatRelative } from "../announcements/announcements";
import { buildThreads, CommentBubble, CommentComposer, ReplyList } from "../components/Comments";
import { confirmAction, EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Menu } from "../components/Menu";
import { BackLink } from "../components/Social";
import { Button, ErrorAlert, Loading } from "../components/ui";
import { coursePath, formatSize, SUPPORT_ACCEPT, useCourse, type CourseDetail, type CourseFile } from "./classroom";
import { AssignmentRow, FileRow, FileUploader } from "./components";

type Tab = "flux" | "supports" | "devoirs" | "participants" | "parametres";

export function CoursePage() {
  const { id = "" } = useParams();
  const course = useCourse(id);
  const [params, setParams] = useSearchParams();
  if (course.isPending) return <main className="page"><Loading /></main>;
  if (course.isError) return <main className="page"><BackLink to="/cours">Mes cours</BackLink><ErrorAlert error={course.error} /></main>;
  const c = course.data;
  const former = c.summary.myRole === "Ancien";
  const tabs: [Tab, string][] = former
    ? [["devoirs", "Mes devoirs"]]
    : [["flux", "Flux"], ["supports", "Supports"], ["devoirs", "Devoirs"], ...(c.isTeacher ? [["participants", "Participants"], ["parametres", "Paramètres"]] as [Tab, string][] : [])];
  const requested = params.get("onglet") as Tab | null;
  const tab: Tab = tabs.some(([k]) => k === requested) ? requested! : tabs[0]![0];
  return (
    <main className="page page-wide page-course">
      <BackLink to="/cours">Mes cours</BackLink>
      <CourseHeader c={c} />
      {former && <p className="cl-note"><Icon name="alert" size={16} /> Tu n'es plus inscrit à ce cours (changement de classe) : tes rendus et tes notes restent consultables en lecture seule.</p>}
      {c.summary.status === "Archive" && <p className="cl-note"><Icon name="alert" size={16} /> Cours archivé : lecture seule, aucun rendu possible.</p>}
      <nav className="tabs" role="group" aria-label="Sections du cours">
        {tabs.map(([k, label]) => (
          <button key={k} type="button" aria-pressed={tab === k} onClick={() => setParams(k === tabs[0]![0] ? {} : { onglet: k }, { replace: true })}>{label}</button>
        ))}
      </nav>
      {tab === "flux" && <Feed c={c} />}
      {tab === "supports" && <Supports c={c} />}
      {tab === "devoirs" && <Assignments c={c} />}
      {tab === "participants" && <People c={c} />}
      {tab === "parametres" && <Settings c={c} />}
    </main>
  );
}

function CourseHeader({ c }: { c: CourseDetail }) {
  return (
    <header className="card cl-cover">
      <span className="cl-cover-band" aria-hidden />
      <div className="cl-cover-body">
        <span className="cl-course-subject">{c.summary.subjectName}</span>
        <h1>{c.summary.title}</h1>
        <p className="muted small">
          {c.summary.program} {c.summary.level} · {c.summary.semester === "S1" ? "Semestre 1" : "Semestre 2"} · {c.summary.academicYear}
          {" · "}{c.teacherList.map((t) => t.name).join(", ")}
        </p>
        {c.description && c.summary.myRole !== "Ancien" && <div className="cl-description"><Markdown source={c.description} /></div>}
      </div>
    </header>
  );
}

// ======================= Flux =======================

type Post = Schemas["CoursePostDto"];

function Feed({ c }: { c: CourseDetail }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "feed", c.summary.id];
  const feed = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/courses/{id}/posts", { params: { path: { id: c.summary.id } } })) });
  const [body, setBody] = useState("");
  const publish = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/courses/{id}/posts", { params: { path: { id: c.summary.id } }, body: { body } })),
    onSuccess: () => { setBody(""); void queryClient.invalidateQueries({ queryKey: key }); toast("Publié : les étudiants sont prévenus."); },
  });
  return (
    <div className="stack">
      {c.canEdit && (
        <form className="card cl-compose" onSubmit={(e) => { e.preventDefault(); publish.mutate(); }}>
          <label className="field"><span>Annonce aux étudiants du cours</span>
            <textarea rows={3} maxLength={5000} value={body} onChange={(e) => setBody(e.target.value)} placeholder="Le TP de jeudi est déplacé en salle 102. **Gras**, *italique*, listes et liens possibles." />
          </label>
          <div className="actions"><Button type="submit" loading={publish.isPending} disabled={!body.trim()}>Publier</Button></div>
          <ErrorAlert error={publish.error} />
        </form>
      )}
      {feed.isPending ? <SkeletonRows count={3} /> : feed.isError ? <ErrorAlert error={feed.error} />
        : feed.data.length === 0 ? <EmptyState icon="feed" title="Aucune annonce pour l'instant">{c.isTeacher ? "Tes annonces apparaîtront ici, avec les commentaires des étudiants." : "Les annonces de tes enseignants apparaîtront ici."}</EmptyState>
          : feed.data.map((p) => <PostCard key={p.id} p={p} courseId={c.summary.id} isTeacher={c.isTeacher} />)}
    </div>
  );
}

function PostCard({ p, courseId, isTeacher }: { p: Post; courseId: string; isTeacher: boolean }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "feed", courseId];
  const user = useCurrentUser();
  const [editing, setEditing] = useState(false);
  const [text, setText] = useState(p.body);
  const [comment, setComment] = useState("");
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [reply, setReply] = useState("");
  const set = (data: Post[]) => queryClient.setQueryData(key, data);
  const update = useMutation({
    mutationFn: () => call(api.PUT("/api/classroom/posts/{id}", { params: { path: { id: p.id } }, body: { body: text } })),
    onSuccess: () => { setEditing(false); void queryClient.invalidateQueries({ queryKey: key }); },
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/classroom/posts/{id}", { params: { path: { id: p.id } } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: key }),
  });
  const send = useMutation({
    mutationFn: (v: { body: string; parentId: string | null }) => call(api.POST("/api/classroom/posts/{id}/comments", { params: { path: { id: p.id } }, body: v })),
    onSuccess: (data, v) => { set(data); if (v.parentId) { setReply(""); setReplyTo(null); } else setComment(""); },
  });
  const action = useMutation({
    mutationFn: ({ id, what }: { id: string; what: "delete" | "report" | "restore" }) =>
      what === "delete" ? call(api.DELETE("/api/classroom/comments/{id}", { params: { path: { id } } }))
        : what === "restore" ? call(api.POST("/api/classroom/comments/{id}/restore", { params: { path: { id } } }))
          : call(api.POST("/api/classroom/comments/{id}/reports", { params: { path: { id } }, body: { reason: "Inapproprie" } })),
    onSuccess: (data, v) => { set(data); if (v.what === "report") toast("Merci, ton signalement a été transmis."); },
  });
  const threads = buildThreads(p.comments);
  const bubble = (cm: Post["comments"][number], isReply: boolean) => (
    <CommentBubble key={cm.id} author={cm.author.name} reply={isReply} time={formatRelative(cm.createdAt)}
      badge={cm.authorIsTeacher ? <span className="badge badge-primary">Enseignant</span> : undefined}
      body={cm.body ?? "Commentaire masqué après des signalements."}
      note={cm.status === "Masque" && isTeacher ? "Masqué après des signalements (visible par les enseignants)." : undefined}
      onReply={p.canComment && !isReply ? () => setReplyTo(cm.id) : undefined}
      menu={[
        cm.canReport && { label: "Signaler", icon: "flag", onSelect: () => action.mutate({ id: cm.id, what: "report" }) },
        isTeacher && cm.status === "Masque" && { label: "Rétablir", icon: "check", onSelect: () => action.mutate({ id: cm.id, what: "restore" }) },
        cm.canDelete && { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer ce commentaire ?", danger: true }).then((ok) => { if (ok) action.mutate({ id: cm.id, what: "delete" }); }) },
      ]} />
  );
  return (
    <article className="card cl-post" id={`post-${p.id}`}>
      <header className="cl-post-head">
        <span><strong>{p.author.name}</strong> <span className="badge badge-primary">Enseignant</span></span>
        <span className="muted small">{formatRelative(p.createdAt)}{p.editedAt && " · modifiée"}</span>
        {p.canEdit && (
          <Menu label="Actions sur l'annonce" items={[
            { label: "Modifier", icon: "file", onSelect: () => setEditing(true) },
            { label: "Supprimer", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: "Supprimer cette annonce ?", danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
          ]} />
        )}
      </header>
      {editing ? (
        <form className="stack" onSubmit={(e) => { e.preventDefault(); update.mutate(); }}>
          <textarea rows={4} maxLength={5000} value={text} onChange={(e) => setText(e.target.value)} />
          <div className="actions"><Button type="submit" size="small" loading={update.isPending}>Enregistrer</Button><Button type="button" size="small" variant="secondary" onClick={() => setEditing(false)}>Annuler</Button></div>
        </form>
      ) : <div className="cl-post-body"><Markdown source={p.body} /></div>}
      <section className="cl-comments" aria-label="Commentaires">
        {threads.length > 0 && (
          <ul className="cm-list">
            {threads.map(({ root, replies }) => (
              <li key={root.id} className="cl-thread">
                <ul className="cm-list">{bubble(root, false)}</ul>
                <ReplyList composer={replyTo === root.id ? (
                  <CommentComposer small autoFocus value={reply} onChange={setReply} pending={send.isPending} placeholder={`Répondre à ${root.author.name}…`}
                    onCancel={() => setReplyTo(null)} onSubmit={() => send.mutate({ body: reply, parentId: root.id })} />
                ) : undefined}>
                  {replies.length > 0 ? replies.map((r) => bubble(r, true)) : undefined}
                </ReplyList>
              </li>
            ))}
          </ul>
        )}
        {p.canComment && user && <CommentComposer value={comment} onChange={setComment} pending={send.isPending && !replyTo} onSubmit={() => send.mutate({ body: comment, parentId: null })} />}
        <ErrorAlert error={send.error ?? action.error} />
      </section>
    </article>
  );
}

// ======================= Supports =======================

type Chapter = Schemas["ChapterDto"];
type MaterialKind = Schemas["MaterialKind"];

function Supports({ c }: { c: CourseDetail }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "chapters", c.summary.id];
  const chapters = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/courses/{id}/chapters", { params: { path: { id: c.summary.id } } })) });
  const [title, setTitle] = useState("");
  const set = (data: Chapter[]) => queryClient.setQueryData(key, data);
  const create = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/courses/{id}/chapters", { params: { path: { id: c.summary.id } }, body: { title } })),
    onSuccess: (d) => { set(d); setTitle(""); },
  });
  const order = useMutation({
    mutationFn: (ids: string[]) => call(api.PUT("/api/classroom/courses/{id}/chapters/order", { params: { path: { id: c.summary.id } }, body: { ids } })),
    onSuccess: set,
  });
  const list = chapters.data ?? [];
  const move = (index: number, delta: number) => {
    const ids = list.map((x) => x.id);
    const [item] = ids.splice(index, 1);
    ids.splice(index + delta, 0, item!);
    order.mutate(ids);
  };
  return (
    <div className="stack">
      {chapters.isPending ? <SkeletonRows count={3} /> : chapters.isError ? <ErrorAlert error={chapters.error} />
        : list.length === 0 ? <EmptyState icon="book" title="Aucun support pour l'instant">{c.isTeacher ? "Crée un chapitre, puis ajoute des fichiers, des liens ou du texte." : "Les supports du cours apparaîtront ici, par chapitre."}</EmptyState>
          : list.map((ch, i) => <ChapterCard key={ch.id} ch={ch} c={c} onSet={set} onMove={c.canEdit ? (d) => move(i, d) : undefined} first={i === 0} last={i === list.length - 1} />)}
      {c.canEdit && (
        <form className="card cl-inline-form" onSubmit={(e) => { e.preventDefault(); create.mutate(); }}>
          <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} placeholder="Nouveau chapitre (ex : Chapitre 2 — Les diodes)" aria-label="Titre du chapitre" />
          <Button type="submit" size="small" loading={create.isPending} disabled={!title.trim()}><Icon name="plus" size={16} /> Ajouter le chapitre</Button>
          <ErrorAlert error={create.error} />
        </form>
      )}
    </div>
  );
}

function ChapterCard({ ch, c, onSet, onMove, first, last }: {
  ch: Chapter; c: CourseDetail; onSet: (d: Chapter[]) => void; onMove?: (delta: number) => void; first: boolean; last: boolean;
}) {
  const [adding, setAdding] = useState(false);
  const [renaming, setRenaming] = useState(false);
  const [name, setName] = useState(ch.title);
  const rename = useMutation({
    mutationFn: () => call(api.PUT("/api/classroom/chapters/{id}", { params: { path: { id: ch.id } }, body: { title: name } })),
    onSuccess: (d) => { onSet(d); setRenaming(false); },
  });
  const remove = useMutation({ mutationFn: () => call(api.DELETE("/api/classroom/chapters/{id}", { params: { path: { id: ch.id } } })), onSuccess: onSet });
  const removeMaterial = useMutation({ mutationFn: (id: string) => call(api.DELETE("/api/classroom/materials/{id}", { params: { path: { id } } })), onSuccess: onSet });
  return (
    <section className="card cl-chapter">
      <header className="cl-chapter-head">
        {renaming ? (
          <form className="cl-inline-form" onSubmit={(e) => { e.preventDefault(); rename.mutate(); }}>
            <input value={name} onChange={(e) => setName(e.target.value)} maxLength={150} aria-label="Titre du chapitre" autoFocus />
            <Button type="submit" size="small" loading={rename.isPending}>OK</Button>
          </form>
        ) : <h2>{ch.title}</h2>}
        {c.canEdit && (
          <Menu label="Actions sur le chapitre" items={[
            { label: "Renommer", icon: "file", onSelect: () => setRenaming(true) },
            onMove && !first && { label: "Monter", icon: "arrowUp", onSelect: () => onMove(-1) },
            onMove && !last && { label: "Descendre", icon: "moveDown", onSelect: () => onMove(1) },
            { label: "Supprimer le chapitre", icon: "trash", danger: true, onSelect: () => void confirmAction({ title: `Supprimer « ${ch.title} » et ses supports ?`, danger: true }).then((ok) => { if (ok) remove.mutate(); }) },
          ]} />
        )}
      </header>
      {ch.materials.length === 0 ? <p className="muted small">Aucun support dans ce chapitre.</p> : (
        <ul className="cl-materials">
          {ch.materials.map((m) => (
            <li key={m.id} className="cl-material">
              <div className="cl-material-head">
                <Icon name={m.kind === "Lien" ? "arrowRight" : m.kind === "Texte" ? "feed" : "file"} size={18} />
                <strong>{m.title}</strong>
                <span className="muted small">{formatRelative(m.createdAt)}</span>
                {c.canEdit && <button type="button" className="icon-btn" aria-label={`Supprimer ${m.title}`} onClick={() => void confirmAction({ title: `Supprimer « ${m.title} » ?`, danger: true }).then((ok) => { if (ok) removeMaterial.mutate(m.id); })}><Icon name="trash" size={16} /></button>}
              </div>
              {m.kind === "Lien" && m.url && <a href={m.url} target="_blank" rel="noopener noreferrer nofollow" className="cl-link">{m.url}</a>}
              {m.body && <div className="cl-material-body"><Markdown source={m.body} /></div>}
              {m.file && <ul className="cl-files"><FileRow file={m.file} /></ul>}
            </li>
          ))}
        </ul>
      )}
      {c.canEdit && (adding ? <MaterialForm courseId={c.summary.id} chapterId={ch.id} onDone={(d) => { onSet(d); setAdding(false); }} onCancel={() => setAdding(false)} />
        : <button type="button" className="btn-link small" onClick={() => setAdding(true)}><Icon name="plus" size={16} /> Ajouter un support</button>)}
      <ErrorAlert error={remove.error ?? removeMaterial.error ?? rename.error} />
    </section>
  );
}

function MaterialForm({ courseId, chapterId, onDone, onCancel }: { courseId: string; chapterId: string; onDone: (d: Chapter[]) => void; onCancel: () => void }) {
  const [kind, setKind] = useState<MaterialKind>("Fichier");
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [url, setUrl] = useState("");
  const [file, setFile] = useState<CourseFile | null>(null);
  const save = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/courses/{id}/materials", {
      params: { path: { id: courseId } },
      body: { chapterId, kind, title, body: body || null, url: kind === "Lien" ? url : null, fileId: kind === "Fichier" ? file?.id ?? null : null },
    })),
    onSuccess: (d) => { toast("Support ajouté : les étudiants le voient dans le cours."); onDone(d); },
  });
  const ready = title.trim() && (kind === "Fichier" ? !!file : kind === "Lien" ? !!url.trim() : !!body.trim());
  return (
    <form className="cl-material-form stack" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
      <div className="segmented" role="radiogroup" aria-label="Type de support">
        {(["Fichier", "Lien", "Texte"] as MaterialKind[]).map((k) => <button key={k} type="button" role="radio" aria-checked={kind === k} onClick={() => setKind(k)}>{k}</button>)}
      </div>
      <label className="field"><span>Titre</span><input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} placeholder="Cours — chapitre 2 (diapositives)" /></label>
      {kind === "Fichier" && (file
        ? <ul className="cl-files"><FileRow file={file} onRemove={() => setFile(null)} /></ul>
        : <FileUploader courseId={courseId} purpose="Support" accept={SUPPORT_ACCEPT} label="Choisir un fichier (PDF, photos, DOCX, PPTX · 20 Mo)" onUploaded={(f) => { setFile(f); if (!title) setTitle(f.name.replace(/\.[a-z0-9]+$/i, "")); }} />)}
      {kind === "Lien" && <label className="field"><span>Adresse</span><input type="url" value={url} onChange={(e) => setUrl(e.target.value)} placeholder="https://…" /></label>}
      {(kind === "Texte" || kind === "Lien" || kind === "Fichier") && (
        <label className="field"><span>{kind === "Texte" ? "Texte" : "Note (facultatif)"}</span>
          <textarea rows={kind === "Texte" ? 5 : 2} maxLength={kind === "Texte" ? 4000 : 500} value={body} onChange={(e) => setBody(e.target.value)} />
        </label>
      )}
      <div className="actions">
        <Button type="submit" size="small" loading={save.isPending} disabled={!ready}>Ajouter</Button>
        <Button type="button" size="small" variant="secondary" onClick={onCancel}>Annuler</Button>
      </div>
      <ErrorAlert error={save.error} />
    </form>
  );
}

// ======================= Devoirs =======================

function Assignments({ c }: { c: CourseDetail }) {
  const list = useQuery({
    queryKey: ["classroom", "assignments", c.summary.id],
    queryFn: () => call(api.GET("/api/classroom/courses/{id}/assignments", { params: { path: { id: c.summary.id } } })),
  });
  return (
    <div className="stack">
      {c.canEdit && <div className="actions"><Link to={`${coursePath(c.summary.id)}/devoirs/nouveau`} className="btn"><Icon name="plus" size={18} /> Nouveau devoir</Link></div>}
      {list.isPending ? <SkeletonRows count={3} /> : list.isError ? <ErrorAlert error={list.error} />
        : list.data.length === 0 ? <EmptyState icon="file" title="Aucun devoir">{c.isTeacher ? "Crée un devoir : les étudiants sont prévenus et le rappel part 24 h avant la date limite." : "Les devoirs du cours apparaîtront ici."}</EmptyState>
          : <ul className="card cl-list">{list.data.map((a) => <AssignmentRow key={a.id} a={a} />)}</ul>}
    </div>
  );
}

// ======================= Participants =======================

function People({ c }: { c: CourseDetail }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "people", c.summary.id];
  const people = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/courses/{id}/people", { params: { path: { id: c.summary.id } } })) });
  const set = (d: Schemas["CoursePeople"]) => queryClient.setQueryData(key, d);
  const id = c.summary.id;
  const act = useMutation({
    mutationFn: ({ userId, what }: { userId: string; what: "accept" | "refuse" | "remove" | "restore" }) =>
      what === "accept" ? call(api.POST("/api/classroom/courses/{id}/requests/{userId}/accept", { params: { path: { id, userId } } }))
        : what === "refuse" ? call(api.POST("/api/classroom/courses/{id}/requests/{userId}/refuse", { params: { path: { id, userId } } }))
          : what === "remove" ? call(api.POST("/api/classroom/courses/{id}/people/{userId}/remove", { params: { path: { id, userId } } }))
            : call(api.POST("/api/classroom/courses/{id}/people/{userId}/restore", { params: { path: { id, userId } } })),
    onSuccess: set,
  });
  const [q, setQ] = useState("");
  const options = useQuery({
    queryKey: ["classroom", "teacher-options", q],
    queryFn: () => call(api.GET("/api/classroom/teacher-options", { params: { query: { q } } })),
    enabled: c.isOwner && q.trim().length >= 2,
  });
  const addTeacher = useMutation({
    mutationFn: (userId: string) => call(api.POST("/api/classroom/courses/{id}/teachers", { params: { path: { id } }, body: { userId } })),
    onSuccess: () => { setQ(""); toast("Co-enseignant ajouté."); void queryClient.invalidateQueries({ queryKey: ["classroom"] }); },
  });
  const removeTeacher = useMutation({
    mutationFn: (userId: string) => call(api.DELETE("/api/classroom/courses/{id}/teachers/{userId}", { params: { path: { id, userId } } })),
    onSuccess: () => { toast("Co-enseignant retiré : il n'a plus accès au cours."); void queryClient.invalidateQueries({ queryKey: ["classroom"] }); },
  });
  if (people.isPending) return <SkeletonRows count={4} />;
  if (people.isError) return <ErrorAlert error={people.error} />;
  const d = people.data;
  const byClass = new Map<string, typeof d.students>();
  for (const s of d.students) byClass.set(s.className ?? "Autre", [...(byClass.get(s.className ?? "Autre") ?? []), s]);
  return (
    <div className="stack">
      <section className="card settings-card">
        <h2>Enseignants</h2>
        <ul className="settings-list">
          {d.teachers.map((t) => (
            <li key={t.userId}>
              <span><strong>{t.name}</strong> <span className="muted small">{t.role === "Proprietaire" ? "propriétaire" : "co-enseignant"}</span></span>
              {c.isOwner && t.role !== "Proprietaire" && c.canEdit && <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Retirer ${t.name} du cours ?`, danger: true }).then((ok) => { if (ok) removeTeacher.mutate(t.userId); })}>Retirer</Button>}
            </li>
          ))}
        </ul>
        {c.isOwner && c.canEdit && (
          <div className="field">
            <label htmlFor="co-teacher">Ajouter un co-enseignant (comptes enseignants uniquement)</label>
            <input id="co-teacher" value={q} onChange={(e) => setQ(e.target.value)} placeholder="Nom de l'enseignant" autoComplete="off" />
            {options.data && options.data.length > 0 && (
              <ul className="cl-options">
                {options.data.filter((o) => !d.teachers.some((t) => t.userId === o.userId)).map((o) => (
                  <li key={o.userId}><button type="button" className="btn-link" onClick={() => addTeacher.mutate(o.userId)}>{o.name}</button></li>
                ))}
              </ul>
            )}
          </div>
        )}
        <ErrorAlert error={addTeacher.error ?? removeTeacher.error} />
      </section>

      {d.requests.length > 0 && (
        <section className="card settings-card">
          <h2>Demandes avec le code d'accès <span className="badge badge-primary">{d.requests.length}</span></h2>
          <ul className="settings-list">
            {d.requests.map((s) => (
              <li key={s.userId}>
                <span><strong>{s.name}</strong> <span className="muted small">{s.className ?? "sans classe"}</span></span>
                <span className="actions">
                  <Button size="small" onClick={() => act.mutate({ userId: s.userId, what: "accept" })}>Accepter</Button>
                  <Button size="small" variant="secondary" onClick={() => act.mutate({ userId: s.userId, what: "refuse" })}>Refuser</Button>
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}

      <section className="card settings-card">
        <h2>Étudiants <span className="muted small">· {d.students.length}</span></h2>
        {d.students.length === 0 && <p className="muted small">Aucun étudiant vérifié dans les classes du cours pour le moment.</p>}
        {[...byClass.entries()].map(([cls, list]) => (
          <div key={cls} className="cl-people-group">
            <h3 className="cl-sub">{cls} <span className="muted">· {list.length}</span></h3>
            <ul className="settings-list">
              {list.map((s) => (
                <li key={s.userId}>
                  <span>{s.name}{s.origin === "Code" && <span className="badge">code d'accès</span>}</span>
                  {c.canEdit && <Button size="small" variant="secondary" onClick={() => void confirmAction({ title: `Retirer ${s.name} du cours ?`, message: "Ses rendus et ses notes restent visibles par les enseignants.", danger: true }).then((ok) => { if (ok) act.mutate({ userId: s.userId, what: "remove" }); })}>Retirer</Button>}
                </li>
              ))}
            </ul>
          </div>
        ))}
      </section>

      {d.removed.length > 0 && (
        <section className="card settings-card">
          <h2>Étudiants retirés</h2>
          <ul className="settings-list">
            {d.removed.map((s) => (
              <li key={s.userId}>
                <span>{s.name} <span className="muted small">{s.className}</span></span>
                {c.canEdit && <Button size="small" variant="secondary" onClick={() => act.mutate({ userId: s.userId, what: "restore" })}>Réintégrer</Button>}
              </li>
            ))}
          </ul>
        </section>
      )}
      <ErrorAlert error={act.error} />
    </div>
  );
}

// ======================= Paramètres =======================

/** Fichier protégé (CSV des notes) : récupéré avec le jeton, puis enregistré. */
export async function downloadWithAuth(url: string, fallbackName: string) {
  const get = () => fetch(url, { headers: { Authorization: `Bearer ${sessionStore.token() ?? ""}` } });
  let response = await get();
  if (response.status === 401 && (await refreshSession())) response = await get();
  if (!response.ok) throw ApiError.fromResponse(response.status, await response.json().catch(() => null));
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)/i.exec(response.headers.get("content-disposition") ?? "")?.[1];
  const blob = await response.blob();
  const link = document.createElement("a");
  link.href = URL.createObjectURL(blob);
  link.download = name ? decodeURIComponent(name) : fallbackName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 10_000);
}

function Settings({ c }: { c: CourseDetail }) {
  const queryClient = useQueryClient();
  const id = c.summary.id;
  const [csvError, setCsvError] = useState<unknown>(null);
  const archive = useMutation({
    mutationFn: (value: boolean) => value
      ? call(api.POST("/api/classroom/courses/{id}/archive", { params: { path: { id } } }))
      : call(api.POST("/api/classroom/courses/{id}/unarchive", { params: { path: { id } } })),
    onSuccess: (d) => { queryClient.setQueryData(["classroom", "course", id], d); void queryClient.invalidateQueries({ queryKey: ["classroom", "courses"] }); toast(d.summary.status === "Archive" ? "Cours archivé." : "Cours de nouveau actif."); },
  });
  const code = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/courses/{id}/code", { params: { path: { id } } })),
    onSuccess: (d) => { queryClient.setQueryData(["classroom", "course", id], d); toast("Nouveau code : l'ancien ne fonctionne plus."); },
  });
  const used = c.storageBytes ?? 0;
  const ratio = used / c.storageQuotaBytes;
  return (
    <div className="stack">
      <section className="card settings-card">
        <h2>Code d'accès</h2>
        <p className="muted small settings-help">Pour un étudiant d'une autre classe (redoublant, cours commun). Chaque demande est validée par un enseignant.</p>
        <div className="cl-code">
          <code>{c.accessCode}</code>
          <Button size="small" variant="secondary" onClick={() => { void navigator.clipboard?.writeText(c.accessCode ?? ""); toast("Code copié."); }}>Copier</Button>
          {c.canEdit && <Button size="small" variant="secondary" loading={code.isPending} onClick={() => code.mutate()}>Nouveau code</Button>}
        </div>
      </section>
      <section className="card settings-card">
        <h2>Cours</h2>
        <ul className="settings-list">
          {c.canEdit && <li><Link to={`${coursePath(id)}/modifier`} className="settings-link"><span><Icon name="file" size={18} /> Modifier le titre, la matière, les classes</span><Icon name="chevronRight" size={18} /></Link></li>}
          <li>
            <button type="button" className="settings-link" onClick={() => { setCsvError(null); downloadWithAuth(`/api/classroom/courses/${id}/grades.csv`, "notes.csv").catch(setCsvError); }}>
              <span><Icon name="arrowDown" size={18} /> Exporter les notes (CSV, Excel)</span><Icon name="chevronRight" size={18} />
            </button>
          </li>
          <li><span className="settings-label">Espace utilisé</span><span className="settings-value tabular">{formatSize(used)} sur 2 Go{ratio >= 0.8 && <span className="badge badge-warning">{Math.round(ratio * 100)} %</span>}</span></li>
          {c.isOwner && (
            <li>
              {c.summary.status === "Actif"
                ? <Button variant="secondary" size="small" loading={archive.isPending} onClick={() => void confirmAction({ title: "Archiver ce cours ?", message: "Fin du semestre : le cours passe en lecture seule (toujours consultable), plus aucun rendu possible." }).then((ok) => { if (ok) archive.mutate(true); })}>Archiver le cours</Button>
                : <Button size="small" loading={archive.isPending} onClick={() => archive.mutate(false)}>Désarchiver</Button>}
            </li>
          )}
        </ul>
        <ErrorAlert error={archive.error ?? code.error ?? csvError} />
      </section>
    </div>
  );
}
