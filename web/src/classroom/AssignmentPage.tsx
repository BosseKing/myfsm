import "./classroom.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { api, call, type Schemas } from "../api/client";
import { Markdown } from "../announcements/components";
import { confirmAction, EmptyState, SkeletonRows, toast } from "../components/Feedback";
import { Icon } from "../components/Icon";
import { Modal } from "../components/Modal";
import { BackLink } from "../components/Social";
import { Button, ErrorAlert, Loading } from "../components/ui";
import {
  assignmentPath, coursePath, dueIn, formatDue, formatExact, points, SUBMISSION_ACCEPT, SUPPORT_ACCEPT, toTunisInput,
  type AssignmentDetail, type CourseFile, type GroupsView, type MySubmission, type SubmissionRow, type SubmissionTable, type VersionDto,
} from "./classroom";
import { FileRow, FileUploader, StatusBadge } from "./components";

const LATE_TEXT = { Refuses: "Rendus en retard refusés", AcceptesEnRetard: "Rendus en retard acceptés (marqués en retard)" } as const;

function useAssignment(id: string) {
  return useQuery({ queryKey: ["classroom", "assignment", id], queryFn: () => call(api.GET("/api/classroom/assignments/{id}", { params: { path: { id } } })) });
}

export function AssignmentPage() {
  const { id: courseId = "", aid = "" } = useParams();
  const a = useAssignment(aid);
  if (a.isPending) return <main className="page"><Loading /></main>;
  if (a.isError) return <main className="page"><BackLink to={coursePath(courseId)}>Le cours</BackLink><ErrorAlert error={a.error} /></main>;
  return a.data.isTeacher ? <TeacherAssignment a={a.data} /> : <StudentAssignment a={a.data} />;
}

function AssignmentHeader({ a, children }: { a: AssignmentDetail; children?: React.ReactNode }) {
  const s = a.summary;
  return (
    <header className="card cl-assignment-head">
      <span className="cl-course-subject">{s.courseTitle}</span>
      <h1>{s.title}</h1>
      <p className="cl-due-line">
        <Icon name="clock" size={18} />
        <span>À rendre le <strong>{formatDue(s.myDueAt)}</strong> (heure de Tunis){s.myDueAt !== s.dueAt && " · prolongation"}</span>
        {s.myStatus && <StatusBadge status={s.myStatus} />}
      </p>
      <p className="muted small">
        Sur {points(s.maxPoints)} points · {s.mode === "Groupe" ? `en groupe de ${a.groupMin} à ${a.groupMax}` : "individuel"} · {LATE_TEXT[s.latePolicy]}
      </p>
      {children}
    </header>
  );
}

function Statement({ a }: { a: AssignmentDetail }) {
  if (!a.statement && a.attachments.length === 0) return null;
  return (
    <section className="card cl-statement">
      <h2>Énoncé</h2>
      {a.statement && <Markdown source={a.statement} />}
      {a.attachments.length > 0 && <ul className="cl-files">{a.attachments.map((f) => <FileRow key={f.id} file={f} />)}</ul>}
    </section>
  );
}

// ======================= Étudiant =======================

function StudentAssignment({ a }: { a: AssignmentDetail }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "my-submission", a.summary.id];
  const mine = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/assignments/{id}/my-submission", { params: { path: { id: a.summary.id } } })) });
  return (
    <main className="page page-wide page-assignment">
      <BackLink to={`${coursePath(a.summary.courseId)}?onglet=devoirs`}>{a.summary.courseTitle}</BackLink>
      <AssignmentHeader a={a} />
      {mine.isPending ? <SkeletonRows count={3} /> : mine.isError ? <ErrorAlert error={mine.error} /> : (
        <div className="cl-columns">
          <div className="stack">
            <Statement a={a} />
            {a.summary.mode === "Groupe" && !mine.data.readOnly && <StudentGroups a={a} onChange={() => void queryClient.invalidateQueries({ queryKey: key })} />}
          </div>
          <div className="stack">
            {mine.data.grade && <GradeCard m={mine.data} />}
            <SubmitCard a={a} m={mine.data} onDone={(d) => { queryClient.setQueryData(key, d); void queryClient.invalidateQueries({ queryKey: ["classroom", "todo"] }); }} />
            {mine.data.versions.length > 0 && <Receipt versions={mine.data.versions} />}
          </div>
        </div>
      )}
    </main>
  );
}

function GradeCard({ m }: { m: MySubmission }) {
  const g = m.grade!;
  return (
    <section className="card cl-grade" aria-label="Ma note">
      <h2>Ma note</h2>
      <p className="cl-grade-value"><strong className="tabular">{points(g.points)}</strong> / {points(g.maxPoints)}</p>
      {g.comment && <blockquote className="cl-grade-comment">{g.comment}</blockquote>}
      {g.average != null && <p className="muted small">Moyenne des notes publiées : {points(g.average)} / {points(g.maxPoints)}</p>}
      <p className="muted small">Seul toi vois ta note.</p>
    </section>
  );
}

/** Dépôt : fichiers de la version courante repris, ajout ou retrait, puis « Rendre » (nouvelle version horodatée par le serveur). */
function SubmitCard({ a, m, onDone }: { a: AssignmentDetail; m: MySubmission; onDone: (d: MySubmission) => void }) {
  const current = m.versions.find((v) => v.current);
  const [files, setFiles] = useState<CourseFile[]>(current?.files.filter((f) => f.kept) ?? []);
  useEffect(() => { setFiles(current?.files.filter((f) => f.kept) ?? []); }, [current?.id]); // eslint-disable-line react-hooks/exhaustive-deps
  const submit = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/assignments/{id}/my-submission", { params: { path: { id: a.summary.id } }, body: { fileIds: files.map((f) => f.id) } })),
    onSuccess: (d) => { onDone(d); toast(`Rendu enregistré le ${formatExact(d.versions[0]!.submittedAt)} : l'accusé de réception est ci-dessous.`); },
  });
  const late = new Date(m.effectiveDue).getTime() < Date.now();
  const changed = files.map((f) => f.id).join() !== (current?.files.map((f) => f.id).join() ?? "");
  const total = files.reduce((sum, f) => sum + f.sizeBytes, 0);
  return (
    <section className="card cl-submit">
      <h2>{m.versions.length === 0 ? "Mon rendu" : "Mon rendu"} <StatusBadge status={m.status} /></h2>
      {m.canSubmit ? (
        <>
          <p className="muted small">
            {late ? "La date limite est passée : ton rendu sera marqué en retard." : `Modifiable jusqu'à la date limite (${dueIn(m.effectiveDue)}). Chaque dépôt crée une nouvelle version.`}
          </p>
          {files.length > 0 && <ul className="cl-files">{files.map((f) => <FileRow key={f.id} file={f} onRemove={() => setFiles(files.filter((x) => x.id !== f.id))} />)}</ul>}
          <FileUploader courseId={a.summary.courseId} purpose="Rendu" accept={SUBMISSION_ACCEPT} disabled={files.length >= 10}
            label="Ajouter un fichier" onUploaded={(f) => setFiles((list) => [...list, f])} />
          <p className="muted small">{files.length}/10 fichiers · {Math.round(total / 1024 / 1024 * 10) / 10} Mo / 50 Mo. PDF, photos, DOCX, PPTX ou ZIP, 25 Mo par fichier ; plusieurs photos envoyées ensemble deviennent un seul PDF.</p>
          <Button loading={submit.isPending} disabled={files.length === 0 || !changed}
            onClick={() => late
              ? void confirmAction({ title: "Rendre en retard ?", message: "La date limite est passée : ce rendu sera marqué en retard." }).then((ok) => { if (ok) submit.mutate(); })
              : submit.mutate()}>
            {m.versions.length === 0 ? "Rendre" : "Rendre une nouvelle version"}
          </Button>
        </>
      ) : <p className="muted">{m.cannotSubmitReason}</p>}
      <ErrorAlert error={submit.error} />
    </section>
  );
}

/** Accusé de réception : preuve en cas de contestation (horodatage du serveur, empreinte SHA-256 de chaque fichier). */
function Receipt({ versions }: { versions: VersionDto[] }) {
  return (
    <section className="card cl-receipt" aria-label="Accusé de réception">
      <h2>Accusé de réception</h2>
      <p className="muted small">Date et heure enregistrées par le serveur (heure de Tunis). L'empreinte SHA-256 identifie exactement chaque fichier reçu.</p>
      <ol className="cl-versions">
        {versions.map((v) => (
          <li key={v.id} className={v.current ? "is-current" : undefined}>
            <p className="cl-version-head">
              <strong>Version {v.number}</strong>
              {v.current && <span className="badge badge-success">version actuelle</span>}
              {v.late && <span className="badge badge-warning">en retard</span>}
            </p>
            <p className="small">Reçue le <strong className="tabular">{formatExact(v.submittedAt)}</strong> · déposée par {v.submittedBy.name}</p>
            <ul className="cl-files">{v.files.map((f) => <FileRow key={f.id} file={f} showHash />)}</ul>
          </li>
        ))}
      </ol>
    </section>
  );
}

function StudentGroups({ a, onChange }: { a: AssignmentDetail; onChange: () => void }) {
  const queryClient = useQueryClient();
  const key = ["classroom", "groups", a.summary.id];
  const view = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/assignments/{id}/groups", { params: { path: { id: a.summary.id } } })) });
  const [name, setName] = useState("");
  const [invite, setInvite] = useState("");
  const done = (d: GroupsView) => { queryClient.setQueryData(key, d); onChange(); };
  const id = a.summary.id;
  const act = useMutation({
    mutationFn: (v: { what: "create" | "invite" | "accept" | "decline" | "leave"; groupId?: string }) => {
      const g = v.groupId ?? "";
      switch (v.what) {
        case "create": return call(api.POST("/api/classroom/assignments/{id}/groups", { params: { path: { id } }, body: { name: name || null, memberIds: null } }));
        case "invite": return call(api.POST("/api/classroom/assignments/{id}/groups/{groupId}/invite", { params: { path: { id, groupId: g } }, body: { userIds: [invite] } }));
        case "accept": return call(api.POST("/api/classroom/assignments/{id}/groups/{groupId}/accept", { params: { path: { id, groupId: g } } }));
        case "decline": return call(api.POST("/api/classroom/assignments/{id}/groups/{groupId}/decline", { params: { path: { id, groupId: g } } }));
        default: return call(api.POST("/api/classroom/assignments/{id}/groups/{groupId}/leave", { params: { path: { id, groupId: g } } }));
      }
    },
    onSuccess: (d, v) => { done(d); if (v.what === "invite") { setInvite(""); toast("Invitation envoyée."); } },
  });
  if (view.isPending) return <SkeletonRows count={2} />;
  if (view.isError) return <ErrorAlert error={view.error} />;
  const v = view.data;
  const mine = v.groups.find((g) => g.mine);
  return (
    <section className="card cl-groups">
      <h2>Mon groupe</h2>
      {a.formation === "Etudiants" && a.groupsLockAt && (
        <p className="muted small">{v.locked ? "Groupes verrouillés : seul l'enseignant peut encore les modifier." : `Groupes à former avant le ${formatDue(a.groupsLockAt)}.`}</p>
      )}
      {a.formation === "Enseignant" && <p className="muted small">L'enseignant compose les groupes.</p>}
      {mine ? (
        <>
          <p><strong>{mine.name}</strong> : {mine.members.map((p) => p.name).join(", ")}</p>
          {mine.invited.length > 0 && <p className="muted small">Invités : {mine.invited.map((p) => p.name).join(", ")}</p>}
          {v.studentsCanEdit && !mine.full && (
            <div className="cl-inline-form">
              <select value={invite} onChange={(e) => setInvite(e.target.value)} aria-label="Camarade à inviter">
                <option value="">Inviter un camarade sans groupe…</option>
                {v.withoutGroup.map((p) => <option key={p.userId} value={p.userId}>{p.name}</option>)}
              </select>
              <Button size="small" disabled={!invite} loading={act.isPending} onClick={() => act.mutate({ what: "invite", groupId: mine.id })}>Inviter</Button>
            </div>
          )}
          {v.studentsCanEdit && <button type="button" className="btn-link small cl-danger-link" onClick={() => void confirmAction({ title: "Quitter ce groupe ?", danger: true }).then((ok) => { if (ok) act.mutate({ what: "leave", groupId: mine.id }); })}>Quitter le groupe</button>}
        </>
      ) : (
        <>
          {v.myInvitations.map((g) => (
            <div key={g.id} className="cl-invitation">
              <span><strong>{g.name}</strong> t'invite : {g.members.map((p) => p.name).join(", ")}</span>
              <span className="actions">
                <Button size="small" onClick={() => act.mutate({ what: "accept", groupId: g.id })}>Accepter</Button>
                <Button size="small" variant="secondary" onClick={() => act.mutate({ what: "decline", groupId: g.id })}>Refuser</Button>
              </span>
            </div>
          ))}
          {v.studentsCanEdit ? (
            <form className="cl-inline-form" onSubmit={(e) => { e.preventDefault(); act.mutate({ what: "create" }); }}>
              <input value={name} onChange={(e) => setName(e.target.value)} maxLength={60} placeholder="Nom du groupe (facultatif)" aria-label="Nom du groupe" />
              <Button type="submit" size="small" loading={act.isPending}>Créer mon groupe</Button>
            </form>
          ) : <p className="muted small">Tu n'as pas de groupe{v.locked || a.formation === "Enseignant" ? " : tu peux rendre seul, ou demander à l'enseignant de te placer." : "."}</p>}
        </>
      )}
      <ErrorAlert error={act.error} />
    </section>
  );
}

// ======================= Enseignant =======================

type TeacherTab = "rendus" | "groupes" | "prolongations" | "enonce";

function TeacherAssignment({ a }: { a: AssignmentDetail }) {
  const [params, setParams] = useSearchParams();
  const tabs: [TeacherTab, string][] = [["rendus", "Rendus"], ...(a.summary.mode === "Groupe" ? [["groupes", "Groupes"]] as [TeacherTab, string][] : []), ["prolongations", "Prolongations"], ["enonce", "Énoncé"]];
  const requested = params.get("onglet") as TeacherTab | null;
  const tab: TeacherTab = tabs.some(([k]) => k === requested) ? requested! : "rendus";
  const table = useQuery({
    queryKey: ["classroom", "table", a.summary.id],
    queryFn: () => call(api.GET("/api/classroom/assignments/{id}/submissions", { params: { path: { id: a.summary.id } } })),
  });
  return (
    <main className="page page-wide page-assignment">
      <BackLink to={`${coursePath(a.summary.courseId)}?onglet=devoirs`}>{a.summary.courseTitle}</BackLink>
      <AssignmentHeader a={a}>
        {a.canEdit && <div className="actions"><Link className="btn btn-secondary btn-small" to={`${assignmentPath(a.summary.courseId, a.summary.id)}/modifier`}><Icon name="file" size={16} /> Modifier</Link></div>}
      </AssignmentHeader>
      <nav className="tabs" role="group" aria-label="Sections du devoir">
        {tabs.map(([k, label]) => <button key={k} type="button" aria-pressed={tab === k} onClick={() => setParams(k === "rendus" ? {} : { onglet: k }, { replace: true })}>{label}</button>)}
      </nav>
      {table.isPending ? <SkeletonRows count={5} /> : table.isError ? <ErrorAlert error={table.error} /> : (
        <>
          {tab === "rendus" && <Submissions t={table.data} />}
          {tab === "groupes" && <TeacherGroups a={a} />}
          {tab === "prolongations" && <Extensions t={table.data} />}
          {tab === "enonce" && <Statement a={a} />}
        </>
      )}
    </main>
  );
}

function Submissions({ t }: { t: SubmissionTable }) {
  const queryClient = useQueryClient();
  const a = t.assignment;
  const [open, setOpen] = useState<SubmissionRow | null>(null);
  const [exportId, setExportId] = useState<string | null>(null);
  const publish = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/assignments/{id}/grades/publish", { params: { path: { id: a.summary.id } }, body: { userIds: null } })),
    onSuccess: (r) => { toast(`${r.published} note${r.published > 1 ? "s" : ""} publiée${r.published > 1 ? "s" : ""} : chaque étudiant est prévenu.`); void queryClient.invalidateQueries({ queryKey: ["classroom"] }); },
  });
  const zip = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/assignments/{id}/export", { params: { path: { id: a.summary.id } } })),
    onSuccess: (d) => setExportId(d.id),
  });
  const exp = useQuery({
    queryKey: ["classroom", "export", exportId],
    queryFn: () => call(api.GET("/api/classroom/exports/{id}", { params: { path: { id: exportId! } } })),
    enabled: !!exportId,
    refetchInterval: (q) => (q.state.data && (q.state.data.status === "Pret" || q.state.data.status === "Echec") ? false : 1500),
  });
  const submitted = t.rows.filter((r) => r.lastSubmittedAt).length;
  return (
    <div className="stack">
      <div className="card cl-toolbar">
        <span className="tabular"><strong>{submitted}</strong> rendu{submitted > 1 ? "s" : ""} sur {t.rows.filter((r) => !r.leftCourse).length}</span>
        <span className="muted small">{t.published} publiée{t.published > 1 ? "s" : ""} · {t.drafts} en brouillon{t.average != null && <> · moyenne {points(t.average)} (visible par vous seuls{a.showAverage ? ", et par les étudiants" : ""})</>}</span>
        <span className="cl-toolbar-actions">
          <Button size="small" disabled={t.drafts === 0 || !a.canEdit} loading={publish.isPending}
            onClick={() => void confirmAction({ title: `Publier ${t.drafts} note${t.drafts > 1 ? "s" : ""} ?`, message: "Chaque étudiant voit seulement sa propre note." }).then((ok) => { if (ok) publish.mutate(); })}>
            Publier les notes
          </Button>
          {exp.data?.status === "Pret" && exp.data.url
            ? <a className="btn btn-secondary btn-small" href={exp.data.url}><Icon name="arrowDown" size={16} /> Archive prête ({exp.data.fileCount} fichiers)</a>
            : <Button size="small" variant="secondary" disabled={submitted === 0} loading={zip.isPending || (!!exportId && exp.data?.status !== "Echec")} onClick={() => zip.mutate()}>Tous les rendus (ZIP)</Button>}
        </span>
        <ErrorAlert error={publish.error ?? zip.error ?? (exp.data?.status === "Echec" ? new Error(exp.data.error ?? "Échec") : null)} />
      </div>
      {t.rows.length === 0 ? <EmptyState icon="users" title="Aucun étudiant inscrit" /> : (
        <div className="card cl-table-wrap">
          <table className="cl-table">
            <thead><tr><th>{a.summary.mode === "Groupe" ? "Groupe / étudiant" : "Étudiant"}</th><th>Statut</th><th>Rendu le</th><th className="num">Note</th><th aria-label="Ouvrir" /></tr></thead>
            <tbody>
              {t.rows.map((r) => (
                <tr key={r.key} className={r.leftCourse ? "is-left" : undefined} onClick={() => setOpen(r)}>
                  <td>
                    <strong>{r.name}</strong>
                    <span className="muted small cl-cell-sub">
                      {r.groupId ? r.grades.map((g) => g.name).join(", ") : r.className}
                      {r.leftCourse && " · a quitté le cours"}
                    </span>
                  </td>
                  <td><StatusBadge status={r.status} />{r.effectiveDue !== a.summary.dueAt && <span className="badge">prolongé</span>}</td>
                  <td className="tabular small">{r.lastSubmittedAt ? `${formatDue(r.lastSubmittedAt)}${r.versionCount > 1 ? ` · v${r.versionCount}` : ""}` : "—"}</td>
                  <td className="num tabular">{r.grades.map((g) => <span key={g.userId} className={g.status === "Brouillon" ? "cl-draft" : undefined}>{points(g.points)}</span>)}</td>
                  <td><Icon name="chevronRight" size={18} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {open && <GradePanel a={a} row={open} onClose={() => setOpen(null)} />}
    </div>
  );
}

/** Correction : versions et fichiers (aperçu, téléchargement), note et commentaire, en brouillon puis publiés. */
function GradePanel({ a, row, onClose }: { a: AssignmentDetail; row: SubmissionRow; onClose: () => void }) {
  const queryClient = useQueryClient();
  const detail = useQuery({
    queryKey: ["classroom", "submission", row.submissionId],
    queryFn: () => call(api.GET("/api/classroom/submissions/{id}", { params: { path: { id: row.submissionId! } } })),
    enabled: !!row.submissionId,
  });
  const [values, setValues] = useState(() => Object.fromEntries(row.grades.map((g) => [g.userId, { points: g.points == null ? "" : String(g.points).replace(".", ","), comment: g.comment ?? "" }])));
  const parse = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));
  const save = useMutation({
    mutationFn: async (publishNow: boolean) => {
      for (const g of row.grades) {
        const v = values[g.userId]!;
        await call(api.PUT("/api/classroom/assignments/{id}/grades/{userId}", { params: { path: { id: a.summary.id, userId: g.userId } }, body: { points: parse(v.points), comment: v.comment || null } }));
      }
      if (publishNow) await call(api.POST("/api/classroom/assignments/{id}/grades/publish", { params: { path: { id: a.summary.id } }, body: { userIds: row.grades.map((g) => g.userId) } }));
    },
    onSuccess: (_, publishNow) => { toast(publishNow ? "Note publiée : l'étudiant est prévenu." : "Note enregistrée en brouillon (invisible pour l'étudiant)."); void queryClient.invalidateQueries({ queryKey: ["classroom"] }); onClose(); },
  });
  const reopen = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/assignments/{id}/reopen", { params: { path: { id: a.summary.id } }, body: { userId: row.groupId ? null : row.userId ?? null, groupId: row.groupId ?? null } })),
    onSuccess: () => { toast("Rendu rouvert : la note repasse en brouillon, l'étudiant est prévenu."); void queryClient.invalidateQueries({ queryKey: ["classroom"] }); onClose(); },
  });
  const published = row.grades.some((g) => g.status === "Publiee");
  const sameForAll = () => {
    const first = values[row.grades[0]!.userId]!;
    setValues(Object.fromEntries(row.grades.map((g) => [g.userId, { ...first }])));
  };
  return (
    <Modal title={row.name} onClose={onClose}
      footer={a.canEdit ? <>
        <Button variant="secondary" loading={save.isPending} onClick={() => save.mutate(false)}>Enregistrer en brouillon</Button>
        <Button loading={save.isPending} onClick={() => save.mutate(true)}>Enregistrer et publier</Button>
      </> : undefined}>
      <div className="stack cl-panel">
        <p><StatusBadge status={row.status} /> {row.lastSubmittedAt ? <span className="small">dernière version le {formatExact(row.lastSubmittedAt)}</span> : <span className="muted small">aucun rendu</span>}</p>
        {detail.isPending && row.submissionId ? <SkeletonRows count={2} avatar={false} /> : detail.data && (
          <ol className="cl-versions">
            {detail.data.versions.map((v) => (
              <li key={v.id} className={v.current ? "is-current" : undefined}>
                <p className="cl-version-head"><strong>Version {v.number}</strong> <span className="small tabular">{formatExact(v.submittedAt)}</span> · {v.submittedBy.name}
                  {v.late && <span className="badge badge-warning">en retard</span>}</p>
                <ul className="cl-files">{v.files.map((f) => <FileRow key={f.id} file={f} showHash={false} />)}</ul>
              </li>
            ))}
          </ol>
        )}
        {published && a.canEdit && (
          <p className="cl-reopen">
            <span className="muted small">Rendu noté : l'étudiant ne peut plus déposer.</span>
            <Button size="small" variant="secondary" loading={reopen.isPending}
              onClick={() => void confirmAction({ title: "Rouvrir ce rendu ?", message: "La note repasse en brouillon (invisible pour l'étudiant), qui pourra déposer une nouvelle version. Il est prévenu." }).then((ok) => { if (ok) reopen.mutate(); })}>
              Rouvrir le rendu
            </Button>
          </p>
        )}
        {row.grades.length > 1 && a.canEdit && <button type="button" className="btn-link small" onClick={sameForAll}>Même note pour tout le groupe</button>}
        {row.grades.map((g) => (
          <fieldset key={g.userId} className="cl-grade-form" disabled={!a.canEdit}>
            <legend>{g.name}{g.leftCourse && <span className="muted small"> · a quitté le cours</span>}{g.status === "Publiee" && <span className="badge badge-success">publiée</span>}</legend>
            <label className="field cl-points"><span>Note / {points(a.summary.maxPoints)}</span>
              <input inputMode="decimal" value={values[g.userId]!.points} onChange={(e) => setValues({ ...values, [g.userId]: { ...values[g.userId]!, points: e.target.value } })} />
            </label>
            <label className="field"><span>Commentaire (visible par l'étudiant une fois publiée)</span>
              <textarea rows={2} maxLength={2000} value={values[g.userId]!.comment} onChange={(e) => setValues({ ...values, [g.userId]: { ...values[g.userId]!, comment: e.target.value } })} />
            </label>
          </fieldset>
        ))}
        <ErrorAlert error={save.error ?? reopen.error} />
      </div>
    </Modal>
  );
}

function TeacherGroups({ a }: { a: AssignmentDetail }) {
  const queryClient = useQueryClient();
  const id = a.summary.id;
  const key = ["classroom", "groups", id];
  const view = useQuery({ queryKey: key, queryFn: () => call(api.GET("/api/classroom/assignments/{id}/groups", { params: { path: { id } } })) });
  const [picked, setPicked] = useState<string[]>([]);
  const done = (d: GroupsView) => { queryClient.setQueryData(key, d); void queryClient.invalidateQueries({ queryKey: ["classroom", "table", id] }); };
  const create = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/assignments/{id}/groups", { params: { path: { id } }, body: { name: null, memberIds: picked } })),
    onSuccess: (d) => { done(d); setPicked([]); },
  });
  const remove = useMutation({
    mutationFn: (groupId: string) => call(api.DELETE("/api/classroom/assignments/{id}/groups/{groupId}", { params: { path: { id, groupId } } })),
    onSuccess: done,
  });
  if (view.isPending) return <SkeletonRows count={3} />;
  if (view.isError) return <ErrorAlert error={view.error} />;
  const v = view.data;
  return (
    <div className="stack">
      {v.groups.length === 0 ? <EmptyState icon="users" title="Aucun groupe">{a.formation === "Etudiants" ? "Les étudiants forment leurs groupes avant la date de verrouillage." : "Compose les groupes ci-dessous."}</EmptyState> : (
        <ul className="card cl-list">
          {v.groups.map((g) => (
            <li key={g.id} className="cl-group-row">
              <span><strong>{g.name}</strong> <span className="muted small">{g.members.map((p) => p.name).join(", ") || "vide"}{g.invited.length > 0 && ` · invités : ${g.invited.map((p) => p.name).join(", ")}`}</span></span>
              {a.canEdit && <button type="button" className="icon-btn" aria-label={`Supprimer ${g.name}`} onClick={() => void confirmAction({ title: `Supprimer ${g.name} ?`, danger: true }).then((ok) => { if (ok) remove.mutate(g.id); })}><Icon name="trash" size={16} /></button>}
            </li>
          ))}
        </ul>
      )}
      <section className="card settings-card">
        <h2>Sans groupe <span className="muted small">· {v.withoutGroup.length}</span></h2>
        {v.withoutGroup.length === 0 ? <p className="muted small">Tous les étudiants ont un groupe.</p> : (
          <>
            <div className="cl-class-grid">
              {v.withoutGroup.map((p) => (
                <label key={p.userId} className="choice">
                  <input type="checkbox" disabled={!a.canEdit || (!picked.includes(p.userId) && picked.length >= a.groupMax)} checked={picked.includes(p.userId)}
                    onChange={() => setPicked(picked.includes(p.userId) ? picked.filter((x) => x !== p.userId) : [...picked, p.userId])} /> {p.name}
                </label>
              ))}
            </div>
            {a.canEdit && <Button size="small" disabled={picked.length === 0} loading={create.isPending} onClick={() => create.mutate()}>Former un groupe ({picked.length}/{a.groupMax})</Button>}
          </>
        )}
        <ErrorAlert error={create.error ?? remove.error} />
      </section>
    </div>
  );
}

function Extensions({ t }: { t: SubmissionTable }) {
  const queryClient = useQueryClient();
  const a = t.assignment;
  const [target, setTarget] = useState("");
  const [due, setDue] = useState(toTunisInput(new Date(new Date(a.summary.dueAt).getTime() + 2 * 86_400_000).toISOString()));
  const done = (d: SubmissionTable) => queryClient.setQueryData(["classroom", "table", a.summary.id], d);
  const grant = useMutation({
    mutationFn: () => {
      const row = t.rows.find((r) => r.key === target)!;
      return call(api.POST("/api/classroom/assignments/{id}/extensions", { params: { path: { id: a.summary.id } }, body: { userId: row.userId ?? null, groupId: row.groupId ?? null, due } }));
    },
    onSuccess: (d) => { done(d); setTarget(""); toast("Prolongation accordée : l'étudiant est prévenu."); },
  });
  const remove = useMutation({
    mutationFn: (extensionId: string) => call(api.DELETE("/api/classroom/assignments/{id}/extensions/{extensionId}", { params: { path: { id: a.summary.id, extensionId } } })),
    onSuccess: done,
  });
  return (
    <div className="stack">
      {t.extensions.length > 0 && (
        <ul className="card cl-list">
          {t.extensions.map((e) => (
            <li key={e.id} className="cl-group-row">
              <span><strong>{e.name}</strong> <span className="muted small">jusqu'au {formatDue(e.dueAt)}</span></span>
              {a.canEdit && <button type="button" className="icon-btn" aria-label={`Retirer la prolongation de ${e.name}`} onClick={() => remove.mutate(e.id)}><Icon name="trash" size={16} /></button>}
            </li>
          ))}
        </ul>
      )}
      {a.canEdit && (
        <form className="card form stack" onSubmit={(e) => { e.preventDefault(); grant.mutate(); }}>
          <h2>Accorder une prolongation</h2>
          <label className="field"><span>{a.summary.mode === "Groupe" ? "Groupe ou étudiant" : "Étudiant"}</span>
            <select value={target} onChange={(e) => setTarget(e.target.value)}>
              <option value="">Choisir…</option>
              {t.rows.filter((r) => !r.leftCourse).map((r) => <option key={r.key} value={r.key}>{r.name}</option>)}
            </select>
          </label>
          <label className="field"><span>Nouvelle date limite (heure de Tunis)</span><input type="datetime-local" value={due} onChange={(e) => setDue(e.target.value)} /></label>
          <div className="actions"><Button type="submit" loading={grant.isPending} disabled={!target || !due}>Accorder</Button></div>
          <ErrorAlert error={grant.error ?? remove.error} />
        </form>
      )}
    </div>
  );
}

// ======================= Créer / modifier un devoir =======================

export function AssignmentFormPage() {
  const { id: courseId = "", aid } = useParams();
  const existing = useQuery({
    queryKey: ["classroom", "assignment", aid],
    queryFn: () => call(api.GET("/api/classroom/assignments/{id}", { params: { path: { id: aid! } } })),
    enabled: !!aid,
  });
  if (aid && existing.isPending) return <main className="page"><Loading /></main>;
  if (aid && existing.isError) return <main className="page"><ErrorAlert error={existing.error} /></main>;
  return <AssignmentForm courseId={courseId} a={existing.data} />;
}

function AssignmentForm({ courseId, a }: { courseId: string; a?: AssignmentDetail }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const defaultDue = () => { const d = new Date(Date.now() + 7 * 86_400_000); return `${toTunisInput(d.toISOString()).slice(0, 10)}T23:59`; };
  const [title, setTitle] = useState(a?.summary.title ?? "");
  const [statement, setStatement] = useState(a?.statement ?? "");
  const [due, setDue] = useState(a ? toTunisInput(a.summary.dueAt) : defaultDue());
  const [maxPoints, setMaxPoints] = useState(a ? String(a.summary.maxPoints) : "20");
  const [mode, setMode] = useState<Schemas["SubmissionMode"]>(a?.summary.mode ?? "Individuel");
  const [groupMin, setGroupMin] = useState(a?.groupMin && a.summary.mode === "Groupe" ? a.groupMin : 2);
  const [groupMax, setGroupMax] = useState(a?.groupMax && a.summary.mode === "Groupe" ? a.groupMax : 2);
  const [formation, setFormation] = useState<Schemas["GroupFormation"]>(a?.formation ?? "Enseignant");
  const [groupsLock, setGroupsLock] = useState(a?.groupsLockAt ? toTunisInput(a.groupsLockAt) : "");
  const [late, setLate] = useState<Schemas["LatePolicy"]>(a?.summary.latePolicy ?? "AcceptesEnRetard");
  const [showAverage, setShowAverage] = useState(a?.showAverage ?? false);
  const [attachments, setAttachments] = useState<CourseFile[]>(a?.attachments ?? []);
  // 23:59 saisi : 23:59:59 (une seconde avant minuit).
  const withSeconds = (v: string) => (v.length === 16 && v.endsWith("23:59") ? `${v}:59` : v);
  const body = {
    title, statement, due: withSeconds(due), maxPoints: Number(maxPoints.replace(",", ".")), mode, groupMin: mode === "Groupe" ? groupMin : null,
    groupMax: mode === "Groupe" ? groupMax : null, formation: mode === "Groupe" ? formation : null,
    groupsLock: mode === "Groupe" && formation === "Etudiants" ? withSeconds(groupsLock) : null, latePolicy: late, showAverage, attachmentIds: attachments.map((f) => f.id),
  };
  const save = useMutation({
    mutationFn: () => a
      ? call(api.PUT("/api/classroom/assignments/{id}", { params: { path: { id: a.summary.id } }, body }))
      : call(api.POST("/api/classroom/courses/{id}/assignments", { params: { path: { id: courseId } }, body })),
    onSuccess: (d) => {
      void queryClient.invalidateQueries({ queryKey: ["classroom"] });
      toast(a ? "Devoir enregistré (statuts et rappel recalculés)." : "Devoir publié : les étudiants sont prévenus, rappel 24 h avant la date limite.");
      navigate(assignmentPath(courseId, d.summary.id));
    },
  });
  const remove = useMutation({
    mutationFn: () => call(api.DELETE("/api/classroom/assignments/{id}", { params: { path: { id: a!.summary.id } } })),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ["classroom"] }); toast("Devoir supprimé."); navigate(`${coursePath(courseId)}?onglet=devoirs`); },
  });
  return (
    <main className="page page-narrow-form">
      <BackLink to={a ? assignmentPath(courseId, a.summary.id) : `${coursePath(courseId)}?onglet=devoirs`}>{a ? a.summary.title : "Le cours"}</BackLink>
      <h1>{a ? "Modifier le devoir" : "Nouveau devoir"}</h1>
      <form className="card form stack" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        <label className="field"><span>Titre</span><input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} required placeholder="TP 3 : filtres actifs" /></label>
        <label className="field"><span>Énoncé</span>
          <textarea rows={6} maxLength={10000} value={statement} onChange={(e) => setStatement(e.target.value)} placeholder="**Gras**, *italique*, listes et liens possibles." />
        </label>
        <div className="field">
          <span className="small">Pièces jointes</span>
          {attachments.length > 0 && <ul className="cl-files">{attachments.map((f) => <FileRow key={f.id} file={f} onRemove={() => setAttachments(attachments.filter((x) => x.id !== f.id))} />)}</ul>}
          <FileUploader courseId={courseId} purpose="PieceJointe" accept={SUPPORT_ACCEPT} label="Ajouter une pièce jointe" onUploaded={(f) => setAttachments((l) => [...l, f])} />
        </div>
        <div className="row">
          <label className="field"><span>Date limite (heure de Tunis)</span><input type="datetime-local" value={due} onChange={(e) => setDue(e.target.value)} required /></label>
          <label className="field"><span>Barème (points)</span><input inputMode="decimal" value={maxPoints} onChange={(e) => setMaxPoints(e.target.value)} required /></label>
        </div>
        <fieldset className="choice-list">
          <legend>Retards</legend>
          <label className="choice"><input type="radio" checked={late === "AcceptesEnRetard"} onChange={() => setLate("AcceptesEnRetard")} /> Acceptés et marqués « en retard »</label>
          <label className="choice"><input type="radio" checked={late === "Refuses"} onChange={() => setLate("Refuses")} /> Refusés après la date limite</label>
        </fieldset>
        <fieldset className="choice-list">
          <legend>Rendu</legend>
          <label className="choice"><input type="radio" checked={mode === "Individuel"} onChange={() => setMode("Individuel")} /> Individuel</label>
          <label className="choice"><input type="radio" checked={mode === "Groupe"} onChange={() => setMode("Groupe")} /> En groupe (binômes, trinômes…)</label>
        </fieldset>
        {mode === "Groupe" && (
          <div className="cl-subform stack">
            <div className="row">
              <label className="field"><span>Taille minimale</span><input type="number" min={2} max={6} value={groupMin} onChange={(e) => setGroupMin(Number(e.target.value))} /></label>
              <label className="field"><span>Taille maximale</span><input type="number" min={2} max={6} value={groupMax} onChange={(e) => setGroupMax(Number(e.target.value))} /></label>
            </div>
            <fieldset className="choice-list">
              <legend>Qui forme les groupes ?</legend>
              <label className="choice"><input type="radio" checked={formation === "Enseignant"} onChange={() => setFormation("Enseignant")} /> L'enseignant</label>
              <label className="choice"><input type="radio" checked={formation === "Etudiants"} onChange={() => setFormation("Etudiants")} /> Les étudiants, avant une date</label>
            </fieldset>
            {formation === "Etudiants" && <label className="field"><span>Verrouillage des groupes (heure de Tunis)</span><input type="datetime-local" value={groupsLock} onChange={(e) => setGroupsLock(e.target.value)} required /></label>}
          </div>
        )}
        <label className="choice"><input type="checkbox" checked={showAverage} onChange={(e) => setShowAverage(e.target.checked)} /> Montrer la moyenne aux étudiants (à partir de 5 notes publiées ; jamais de classement)</label>
        <ErrorAlert error={save.error ?? remove.error} />
        <div className="actions">
          <Button type="submit" loading={save.isPending} disabled={!title.trim() || !due}>{a ? "Enregistrer" : "Publier le devoir"}</Button>
          {a && <Button type="button" variant="danger" loading={remove.isPending} onClick={() => void confirmAction({ title: "Supprimer ce devoir ?", message: "Impossible s'il a déjà des rendus ou des notes.", danger: true }).then((ok) => { if (ok) remove.mutate(); })}>Supprimer</Button>}
        </div>
      </form>
    </main>
  );
}

