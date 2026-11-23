import { useQuery } from "@tanstack/react-query";
import { useRef, useState } from "react";
import { Link } from "react-router";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon, type IconName } from "../components/Icon";
import { toast } from "../components/Feedback";
import { ErrorAlert } from "../components/ui";
import { ApiError } from "../api/errors";
import {
  assignmentPath, coursePath, dueIn, formatDue, formatSize, openCourseFile, STATUS_BADGE, STATUS_LABELS, uploadCourseFiles,
  type AssignmentSummary, type CourseFile, type CourseSummary, type FilePurpose, type SubmissionStatus,
} from "./classroom";

export function StatusBadge({ status }: { status: SubmissionStatus | null }) {
  if (!status) return null;
  return <span className={`badge ${STATUS_BADGE[status]}`.trim()}>{STATUS_LABELS[status]}</span>;
}

const KIND_ICON: Record<string, IconName> = { Pdf: "file", Jpeg: "camera", Png: "camera", Docx: "file", Pptx: "file", Zip: "book" };

/** Une ligne de fichier : nom, taille, et (si gardé) aperçu ou téléchargement. Empreinte facultative (accusé de réception). */
export function FileRow({ file, showHash, onRemove }: { file: CourseFile; showHash?: boolean; onRemove?: () => void }) {
  const [error, setError] = useState<unknown>(null);
  const open = (download: boolean) => { setError(null); openCourseFile(file.id, download).catch(setError); };
  return (
    <li className="cl-file">
      <span className="i-avatar cl-file-icon"><Icon name={KIND_ICON[file.kind] ?? "file"} size={18} /></span>
      <span className="cl-file-main">
        <span className="cl-file-name">{file.name}</span>
        <span className="cl-file-meta">
          {formatSize(file.sizeBytes)} · {file.kind.toUpperCase()}
          {!file.kept && <> · <span className="cl-not-kept">fichier non conservé</span></>}
        </span>
        {error != null && <ErrorAlert error={error} />}
      </span>
      <span className="cl-file-actions">
        {file.kept && file.previewable && <button type="button" className="icon-btn" aria-label={`Aperçu de ${file.name}`} onClick={() => open(false)}><Icon name="search" size={18} /></button>}
        {file.kept && <button type="button" className="icon-btn" aria-label={`Télécharger ${file.name}`} onClick={() => open(true)}><Icon name="arrowDown" size={18} /></button>}
        {onRemove && <button type="button" className="icon-btn" aria-label={`Retirer ${file.name}`} onClick={onRemove}><Icon name="x" size={18} /></button>}
      </span>
      {showHash && <code className="cl-hash" title="Empreinte SHA-256 du fichier enregistré">SHA-256 {file.sha256}</code>}
    </li>
  );
}

/**
 * Bouton d'envoi d'un fichier : un fichier, ou plusieurs photos (assemblées en un PDF par le serveur).
 * Rendus : PDF, photos, DOCX, PPTX, ZIP (25 Mo). Supports : PDF, photos, DOCX, PPTX (20 Mo).
 */
export function FileUploader({ courseId, purpose, accept, label, onUploaded, disabled }: {
  courseId: string; purpose: FilePurpose; accept: string; label: string; onUploaded: (file: CourseFile) => void; disabled?: boolean;
}) {
  const input = useRef<HTMLInputElement>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const [error, setError] = useState<unknown>(null);
  const send = async (files: File[]) => {
    if (files.length === 0) return;
    setError(null);
    setProgress(0);
    try {
      const images = files.every((f) => f.type.startsWith("image/"));
      if (files.length > 1 && !images) throw new ApiError("Plusieurs fichiers à la fois : seulement des photos (assemblées en un PDF). Sinon, envoie-les un par un.", 400, "photos_only", {}, {});
      onUploaded(await uploadCourseFiles(courseId, purpose, files, setProgress));
    } catch (e) {
      setError(e);
    } finally {
      setProgress(null);
    }
  };
  return (
    <div className="cl-uploader">
      <input ref={input} type="file" accept={accept} multiple hidden onChange={(e) => { const f = [...(e.target.files ?? [])]; e.target.value = ""; void send(f); }} />
      <button type="button" className="btn btn-secondary btn-small" disabled={disabled || progress !== null} onClick={() => input.current?.click()}>
        {progress !== null ? <><span className="spinner" aria-hidden /> Envoi… {Math.round(progress * 100)} %</> : <><Icon name="plus" size={16} /> {label}</>}
      </button>
      <ErrorAlert error={error} />
    </div>
  );
}

const SEMESTER_LABEL = { S1: "Semestre 1", S2: "Semestre 2" } as const;

export function CourseCard({ c }: { c: CourseSummary }) {
  const teacher = c.myRole === "Proprietaire" || c.myRole === "CoEnseignant" || c.myRole === "Admin";
  return (
    <Link to={coursePath(c.id)} className={`card cl-course${c.status === "Archive" ? " is-archived" : ""}`}>
      <span className="cl-course-band" aria-hidden />
      <span className="cl-course-subject">{c.subjectName}</span>
      <strong className="cl-course-title">{c.title}</strong>
      <span className="cl-course-meta">{c.program} {c.level} · {SEMESTER_LABEL[c.semester]} · {c.academicYear}</span>
      <span className="cl-course-meta">{c.teachers.join(", ")}</span>
      <span className="cl-course-foot">
        {c.status === "Archive" && <span className="badge">Archivé</span>}
        {c.myRole === "Ancien" && <span className="badge">Ancien cours</span>}
        {c.toDo > 0 && <span className="badge badge-primary">{teacher ? `${c.toDo} rendu${c.toDo > 1 ? "s" : ""} à noter` : `${c.toDo} à rendre`}</span>}
      </span>
    </Link>
  );
}

/** Devoir dans une liste : titre, cours, date limite (heure de Tunis), statut ou compteurs. */
export function AssignmentRow({ a, showCourse }: { a: AssignmentSummary; showCourse?: boolean }) {
  const extended = a.myDueAt !== a.dueAt;
  return (
    <li>
      <Link to={assignmentPath(a.courseId, a.id)} className="cl-assignment">
        <span className="i-avatar"><Icon name="file" size={20} /></span>
        <span className="cl-assignment-main">
          <strong>{a.title}</strong>
          <span className="muted small">
            {showCourse && <>{a.courseTitle} · </>}
            À rendre le {formatDue(a.myDueAt)}{extended && " (prolongation)"}
            {a.myStatus === "ARendre" && <> · {dueIn(a.myDueAt)}</>}
            {a.mode === "Groupe" && " · en groupe"}
          </span>
        </span>
        <span className="cl-assignment-aside">
          {a.myStatus ? <StatusBadge status={a.myStatus} /> : (
            <span className="muted small tabular">{a.submitted ?? 0}/{a.expected ?? 0} rendus{(a.toGrade ?? 0) > 0 && <> · <span className="badge badge-primary">{a.toGrade} à noter</span></>}</span>
          )}
        </span>
      </Link>
    </li>
  );
}

/**
 * Classes du cours : les classes de la filière et du niveau choisis (cases à cocher), plus des classes d'autres
 * filières si besoin (cours commun).
 */
export function ClassesPicker({ program, level, value, onChange }: { program: string; level: number; value: string[]; onChange: (ids: string[]) => void }) {
  const tree = useQuery(groupTreeQuery);
  const [other, setOther] = useState("");
  const all = (tree.data?.programs ?? []).flatMap((p) => p.levels.flatMap((l) => l.tds.flatMap((td) => td.tps.map((tp) => ({ ...tp, program: p.program, level: l.level })))));
  const here = all.filter((c) => c.program === program && c.level === level);
  const extra = value.filter((id) => !here.some((c) => c.groupId === id)).map((id) => all.find((c) => c.groupId === id)).filter(Boolean) as typeof all;
  const toggle = (id: string) => onChange(value.includes(id) ? value.filter((x) => x !== id) : [...value, id]);
  return (
    <fieldset className="cl-classes">
      <legend>Classes concernées</legend>
      {here.length === 0 ? <p className="muted small">Choisis d'abord la filière et le niveau.</p> : (
        <>
          <div className="actions">
            <button type="button" className="btn-link small" onClick={() => onChange([...new Set([...value, ...here.map((c) => c.groupId)])])}>Tout cocher</button>
            <button type="button" className="btn-link small" onClick={() => onChange(value.filter((id) => !here.some((c) => c.groupId === id)))}>Tout décocher</button>
          </div>
          <div className="cl-class-grid">
            {here.map((c) => (
              <label key={c.groupId} className="choice"><input type="checkbox" checked={value.includes(c.groupId)} onChange={() => toggle(c.groupId)} /> {c.displayName ?? c.fullName}</label>
            ))}
          </div>
        </>
      )}
      {extra.length > 0 && (
        <div className="chips">
          {extra.map((c) => <button key={c.groupId} type="button" className="chip" onClick={() => toggle(c.groupId)}>{c.fullName} <Icon name="x" size={14} /></button>)}
        </div>
      )}
      <label className="field">
        <span className="small">Ajouter une classe d'une autre filière (cours commun)</span>
        <select value={other} onChange={(e) => { const id = e.target.value; if (id && !value.includes(id)) { onChange([...value, id]); toast("Classe ajoutée.", "info"); } setOther(""); }}>
          <option value="">Choisir…</option>
          {all.filter((c) => !(c.program === program && c.level === level)).map((c) => <option key={c.groupId} value={c.groupId}>{c.fullName}</option>)}
        </select>
      </label>
    </fieldset>
  );
}
