import "./classroom.css";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { EmptyState, SkeletonGrid, SkeletonRows, toast } from "../components/Feedback";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon } from "../components/Icon";
import { BackLink } from "../components/Social";
import { Button, ErrorAlert, Loading } from "../components/ui";
import { coursePath, formatDue, useClassroomMe, useCourse, useCourses, useToDo, type Semester } from "./classroom";
import { AssignmentRow, ClassesPicker, CourseCard } from "./components";

// ======================= Mes cours =======================

export function CoursesPage() {
  const me = useClassroomMe();
  const user = useCurrentUser();
  const courses = useCourses();
  const student = user.role === "Etudiant" || user.role === "Delegue";
  if (me.data && !me.data.enabled) return <main className="page"><EmptyState icon="book" title="Les cours ne sont pas encore ouverts" /></main>;
  return (
    <main className="page page-wide page-courses">
      <header className="cl-head">
        <div>
          <h1>Mes cours</h1>
          <p className="muted">{student ? "Les cours de ta classe, leurs supports et tes devoirs." : "Tes cours, leurs supports, les devoirs et les rendus."}</p>
        </div>
        <div className="actions">
          {student && <Link to="/cours/a-rendre" className="btn btn-secondary"><Icon name="clock" size={18} /> À rendre</Link>}
          {me.data?.canCreate && <Link to="/cours/nouveau" className="btn"><Icon name="plus" size={18} /> Nouveau cours</Link>}
        </div>
      </header>
      {student && <JoinWithCode />}
      {courses.isPending ? <SkeletonGrid count={3} label="Chargement des cours" /> : courses.isError ? <ErrorAlert error={courses.error} /> : (
        <>
          {courses.data.active.length === 0 ? (
            <EmptyState icon="book" title="Aucun cours pour le moment">
              {student ? "Les cours de tes enseignants apparaîtront ici automatiquement. Un code d'accès ? Saisis-le ci-dessus."
                : me.data?.canCreate ? "Crée ton premier cours : tes classes y seront inscrites automatiquement."
                  : "Pendant la phase pilote, l'administration autorise les enseignants à créer des cours."}
            </EmptyState>
          ) : <div className="cl-grid">{courses.data.active.map((c) => <CourseCard key={c.id} c={c} />)}</div>}
          {courses.data.archived.length > 0 && (
            <section className="cl-section"><h2>Cours archivés</h2><div className="cl-grid">{courses.data.archived.map((c) => <CourseCard key={c.id} c={c} />)}</div></section>
          )}
          {courses.data.former.length > 0 && (
            <section className="cl-section">
              <h2>Anciens cours</h2>
              <p className="muted small">Cours de ton ancienne classe : tes rendus et tes notes restent consultables.</p>
              <div className="cl-grid">{courses.data.former.map((c) => <CourseCard key={c.id} c={c} />)}</div>
            </section>
          )}
        </>
      )}
    </main>
  );
}

/** Redoublant, autre classe : demande avec le code d'accès, validée par l'enseignant. */
function JoinWithCode() {
  const [code, setCode] = useState("");
  const [open, setOpen] = useState(false);
  const join = useMutation({
    mutationFn: () => call(api.POST("/api/classroom/join", { body: { code } })),
    onSuccess: (r) => { toast(`Demande envoyée pour « ${r.title} » : un enseignant va la valider.`); setCode(""); setOpen(false); },
  });
  if (!open) return <p className="cl-join-link"><button type="button" className="btn-link small" onClick={() => setOpen(true)}><Icon name="key" size={16} /> J'ai un code d'accès</button></p>;
  return (
    <form className="card cl-join" onSubmit={(e) => { e.preventDefault(); join.mutate(); }}>
      <label className="field">
        <span>Code d'accès du cours</span>
        <input value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} maxLength={9} placeholder="ABC2DEF" autoCapitalize="characters" autoComplete="off" />
        <span className="hint">Pour un cours d'une autre classe (redoublement, cours commun) : ton enseignant te donne ce code et valide ta demande.</span>
      </label>
      <div className="actions">
        <Button type="submit" loading={join.isPending} disabled={code.trim().length < 7}>Envoyer la demande</Button>
        <Button type="button" variant="secondary" onClick={() => setOpen(false)}>Annuler</Button>
      </div>
      <ErrorAlert error={join.error} />
    </form>
  );
}

// ======================= Nouveau cours / modifier =======================

export function CourseFormPage({ admin }: { admin?: boolean }) {
  const { id } = useParams();
  const existing = useCourse(id ?? "");
  if (id && existing.isPending) return <main className="page"><Loading /></main>;
  if (id && existing.isError) return <main className="page"><ErrorAlert error={existing.error} /></main>;
  return <CourseForm course={id ? existing.data : undefined} admin={admin} />;
}

function CourseForm({ course, admin }: { course?: Awaited<ReturnType<typeof useCourse>>["data"]; admin?: boolean }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const tree = useQuery(groupTreeQuery);
  const [program, setProgram] = useState(course?.summary.program ?? "");
  const [level, setLevel] = useState(course?.summary.level ?? 0);
  const [subject, setSubject] = useState(course?.subjectKey ?? "");
  const [title, setTitle] = useState(course?.summary.title ?? "");
  const [description, setDescription] = useState(course?.description ?? "");
  const [semester, setSemester] = useState<Semester>(course?.summary.semester ?? "S1");
  const [classes, setClasses] = useState<string[]>(course?.classList.map((c) => c.id) ?? []);
  const [teacherQuery, setTeacherQuery] = useState("");
  const [teacher, setTeacher] = useState<{ userId: string; name: string } | null>(null);

  const subjects = useQuery({
    queryKey: ["classroom", "subjects", program, level],
    queryFn: () => call(api.GET("/api/classroom/subjects", { params: { query: { program, level } } })),
    enabled: !!program && level > 0,
  });
  const teachers = useQuery({
    queryKey: ["classroom", "teacher-options", teacherQuery],
    queryFn: () => call(api.GET("/api/classroom/teacher-options", { params: { query: { q: teacherQuery } } })),
    enabled: !!admin && teacherQuery.trim().length >= 2,
  });
  useEffect(() => {
    if (subjects.data && subject && !subjects.data.some((s) => s.key === subject)) setSubject("");
  }, [subjects.data, subject]);

  const programs = tree.data?.programs ?? [];
  const levels = programs.find((p) => p.program === program)?.levels ?? [];
  const body = { title, description: description || null, subjectKey: subject, program, level, semester, classIds: classes };
  const save = useMutation({
    mutationFn: () => course
      ? call(api.PUT("/api/classroom/courses/{id}", { params: { path: { id: course.summary.id } }, body }))
      : admin
        ? call(api.POST("/api/admin/classroom/courses", { body: { teacherId: teacher!.userId, course: body } }))
        : call(api.POST("/api/classroom/courses", { body })),
    onSuccess: (c) => {
      void queryClient.invalidateQueries({ queryKey: ["classroom"] });
      toast(course ? "Cours enregistré." : "Cours créé : les étudiants des classes choisies y sont inscrits.");
      navigate(admin ? "/admin/classroom" : coursePath(c.summary.id));
    },
  });

  return (
    <main className="page page-narrow-form">
      <BackLink to={course ? coursePath(course.summary.id) : admin ? "/admin/classroom" : "/cours"}>{course ? course.summary.title : admin ? "Classroom" : "Mes cours"}</BackLink>
      <h1>{course ? "Modifier le cours" : admin ? "Créer un cours pour un enseignant" : "Nouveau cours"}</h1>
      <form className="card form stack" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        {admin && !course && (
          <div className="field">
            <label htmlFor="cl-teacher">Enseignant (propriétaire du cours)</label>
            {teacher ? (
              <p className="cl-picked">{teacher.name} <button type="button" className="btn-link small" onClick={() => setTeacher(null)}>Changer</button></p>
            ) : (
              <>
                <input id="cl-teacher" value={teacherQuery} onChange={(e) => setTeacherQuery(e.target.value)} placeholder="Nom de l'enseignant" autoComplete="off" />
                <ul className="cl-options">
                  {teachers.data?.map((t) => <li key={t.userId}><button type="button" className="btn-link" onClick={() => setTeacher(t)}>{t.name}</button></li>)}
                </ul>
              </>
            )}
          </div>
        )}
        <div className="row">
          <label className="field"><span>Filière</span>
            <select value={program} onChange={(e) => { setProgram(e.target.value); setLevel(0); setClasses([]); }}>
              <option value="">Choisir…</option>
              {programs.map((p) => <option key={p.program} value={p.program}>{p.program} — {p.name}</option>)}
            </select>
          </label>
          <label className="field"><span>Niveau</span>
            <select value={level || ""} onChange={(e) => { setLevel(Number(e.target.value)); setClasses([]); }} disabled={!program}>
              <option value="">Choisir…</option>
              {levels.map((l) => <option key={l.level} value={l.level}>{l.level}{l.level === 1 ? "re" : "e"} année</option>)}
            </select>
          </label>
        </div>
        <label className="field"><span>Matière (emploi du temps)</span>
          <select value={subject} onChange={(e) => { setSubject(e.target.value); if (!title) setTitle(e.target.selectedOptions[0]?.text ?? ""); }} disabled={!subjects.data}>
            <option value="">{subjects.data?.length === 0 ? "Aucune matière dans l'emploi du temps" : "Choisir…"}</option>
            {subjects.data?.map((s) => <option key={s.key} value={s.key}>{s.name}</option>)}
          </select>
        </label>
        <label className="field"><span>Titre du cours</span>
          <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} required placeholder="Électronique analogique" />
        </label>
        <label className="field"><span>Semestre</span>
          <div className="segmented" role="radiogroup">
            {(["S1", "S2"] as Semester[]).map((s) => <button key={s} type="button" role="radio" aria-checked={semester === s} onClick={() => setSemester(s)}>{s === "S1" ? "Semestre 1" : "Semestre 2"}</button>)}
          </div>
        </label>
        <ClassesPicker program={program} level={level} value={classes} onChange={setClasses} />
        <label className="field"><span>Description (facultatif)</span>
          <textarea rows={4} maxLength={4000} value={description} onChange={(e) => setDescription(e.target.value)} placeholder="Objectifs, organisation, modalités d'évaluation…" />
        </label>
        <p className="muted small">Les étudiants vérifiés des classes choisies sont inscrits automatiquement (et suivent un changement de classe). Les autres rejoignent avec le code d'accès.</p>
        <ErrorAlert error={save.error} />
        <div className="actions">
          <Button type="submit" loading={save.isPending} disabled={!subject || !title.trim() || classes.length === 0 || (admin && !course && !teacher)}>
            {course ? "Enregistrer" : "Créer le cours"}
          </Button>
        </div>
      </form>
    </main>
  );
}

// ======================= À rendre =======================

export function ToDoPage() {
  const todo = useToDo();
  return (
    <main className="page">
      <BackLink to="/cours">Mes cours</BackLink>
      <h1>À rendre</h1>
      <p className="muted">Triés par date limite (heure de Tunis).</p>
      {todo.isPending ? <SkeletonRows count={4} /> : todo.isError ? <ErrorAlert error={todo.error} />
        : todo.data.length === 0 ? <EmptyState icon="check" title="Rien à rendre">Tu es à jour dans tous tes cours.</EmptyState>
          : <ul className="card cl-list">{todo.data.map((a) => <AssignmentRow key={a.id} a={a} showCourse />)}</ul>}
    </main>
  );
}

/** Accueil (étudiant inscrit à un cours) : devoirs des 7 prochains jours. */
export function DueSoonCard() {
  const me = useClassroomMe();
  const user = useCurrentUser();
  const student = user.role === "Etudiant" || user.role === "Delegue";
  const todo = useToDo(7, !!me.data?.showNav && student);
  if (!me.data?.showNav || !student) return null;
  const items = todo.data ?? [];
  if (!todo.isPending && items.length === 0) return null; // rien à rendre : pas de bloc
  return (
    <section className="side-card cl-due" aria-label="À rendre bientôt">
      <h2 className="side-title"><span>À rendre bientôt</span></h2>
      {todo.isPending ? <p className="muted small">Chargement…</p>
        : items.length === 0 ? <p className="muted small">Rien à rendre ces 7 prochains jours.</p>
          : (
            <ul className="cl-due-list">
              {items.slice(0, 4).map((a) => (
                <li key={a.id}>
                  <Link to={`/cours/${a.courseId}/devoirs/${a.id}`}>
                    <strong>{a.title}</strong>
                    <span className="muted small">{a.courseTitle} · {formatDue(a.myDueAt)}</span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
      <Link to="/cours/a-rendre" className="side-more">Tout voir <Icon name="arrowRight" size={16} /></Link>
    </section>
  );
}
