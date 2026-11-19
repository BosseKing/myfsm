import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { api, call } from "../api/client";
import { ApiError } from "../api/errors";
import { useCurrentUser } from "../auth/session";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert, TextField } from "../components/ui";
import { ResourceRow, ScopePicker, VerifyGate } from "./components";
import {
  compressPhoto, isForbidden, levelLabel, needsExam, TYPES, uploadFiles, useCatalog,
  type ExamSession, type ResourceType, type UploadedFile,
} from "./resources";
import { ChoiceCard, FormPage, FormSection, SubmitBar, Switch } from "../components/Form";
import { Skeleton, SkeletonCard } from "../components/Feedback";
import "../components/detail.css";

type Photo = { id: string; file: File; url: string };
const MAX_PHOTOS = 20;

/** Dépôt (et modification) d'une ressource, utilisable depuis un téléphone. */
export function DepositPage() {
  const { id } = useParams();
  const editing = !!id;
  const existing = useQuery({
    queryKey: ["resources", "detail", id],
    queryFn: () => call(api.GET("/api/resources/{id}", { params: { path: { id: id! } } })),
    enabled: editing,
  });

  if (editing && existing.isPending) return <main className="page page-form"><SkeletonCard /></main>;
  if (editing && existing.isError) return <main className="page"><ErrorAlert error={existing.error} /></main>;
  return <DepositForm edit={existing.data} />;
}

function DepositForm({ edit }: { edit?: import("./resources").ResourceDetail }) {
  const user = useCurrentUser();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [params] = useSearchParams();
  const teacher = user.role === "Enseignant" || user.role === "Admin";

  // ---------- Étape 1 : fichier ----------
  const [photos, setPhotos] = useState<Photo[]>([]);
  const [uploaded, setUploaded] = useState<UploadedFile | null>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const [uploadError, setUploadError] = useState<unknown>(null);
  const cameraInput = useRef<HTMLInputElement>(null);
  const photoInput = useRef<HTMLInputElement>(null);
  const fileInput = useRef<HTMLInputElement>(null);

  useEffect(() => () => photos.forEach((p) => URL.revokeObjectURL(p.url)), [photos]);

  const addPhotos = (files: FileList | null) => {
    if (!files) return;
    const added = [...files].filter((f) => f.type.startsWith("image/")).slice(0, MAX_PHOTOS - photos.length)
      .map((file) => ({ id: crypto.randomUUID(), file, url: URL.createObjectURL(file) }));
    setPhotos((list) => [...list, ...added]);
  };
  const move = (index: number, delta: number) => setPhotos((list) => {
    const next = [...list];
    const [item] = next.splice(index, 1);
    next.splice(index + delta, 0, item!);
    return next;
  });

  const send = async (files: File[]) => {
    setUploadError(null);
    setProgress(0);
    try {
      const prepared = await Promise.all(files.map(compressPhoto));
      setUploaded(await uploadFiles(prepared, setProgress));
    } catch (error) {
      setUploadError(error);
    } finally {
      setProgress(null);
    }
  };

  // ---------- Étape 2 : informations ----------
  const own = useCatalog();
  const [program, setProgram] = useState(edit?.resource.program ?? params.get("filiere") ?? "");
  const [level, setLevel] = useState(edit?.resource.level ?? (params.get("niveau") ? Number(params.get("niveau")) : 0));
  // Étudiant : sa filière et son niveau. Enseignant (sans classe) : la première filière, modifiable.
  const tree = useQuery(groupTreeQuery);
  useEffect(() => {
    if (program) return;
    if (own.data) { setProgram(own.data.program); setLevel(own.data.level); return; }
    const first = tree.data?.programs[0];
    if (own.isError && first) { setProgram(first.program); setLevel(first.levels[0]?.level ?? 1); }
  }, [own.data, own.isError, tree.data, program]);
  const catalog = useCatalog(program || null, level || null);
  const quota = useQuery({ queryKey: ["resources", "quota"], queryFn: () => call(api.GET("/api/resources/quota")) });

  const [subject, setSubject] = useState(edit?.resource.subjectKey ?? params.get("matiere") ?? "");
  const [type, setType] = useState<ResourceType>(edit?.resource.type ?? "Cours");
  const [examYear, setExamYear] = useState<string>(edit?.resource.examYear ? String(edit.resource.examYear) : "");
  const [examSession, setExamSession] = useState<ExamSession>(edit?.resource.examSession ?? "Principale");
  const [title, setTitle] = useState(edit?.resource.title ?? "");
  const [description, setDescription] = useState(edit?.description ?? "");
  const [anonymous, setAnonymous] = useState(edit?.anonymous ?? false);
  const [rules, setRules] = useState(!!edit);

  const ownLevels = useMemo(() => Array.from({ length: own.data?.level ?? 1 }, (_, i) => i + 1), [own.data]);

  const save = useMutation({
    mutationFn: () => {
      const exam = needsExam(type);
      const common = {
        subjectKey: subject, type, title, description: description || null, anonymous,
        examYear: exam ? Number(examYear) || null : null, examSession: exam ? examSession : null,
      };
      return edit
        ? call(api.PUT("/api/resources/{id}", { params: { path: { id: edit.resource.id } }, body: common }))
        : call(api.POST("/api/resources", { body: { ...common, fileId: uploaded!.fileId, program, level, acceptRules: rules } }));
    },
    onSuccess: (detail) => {
      void queryClient.invalidateQueries({ queryKey: ["resources"] });
      navigate(`/ressources/${detail.resource.id}`, { replace: true });
    },
  });

  if (own.isError && isForbidden(own.error)) return <main className="page"><VerifyGate /></main>;

  const duplicateId = save.error instanceof ApiError && save.error.code === "duplicate_resource" ? String(save.error.extensions.existingId) : null;
  const submit = (e: FormEvent) => { e.preventDefault(); save.mutate(); };

  const reason = !edit && !uploaded ? "Commence par envoyer le fichier."
    : !subject ? "Choisis la matière."
      : title.trim().length < 3 ? "Donne un titre (3 caractères au moins)."
        : needsExam(type) && !examYear ? "Indique l'année de l'examen."
          : !edit && !rules ? "Confirme que ton document respecte les règles."
            : null;

  return (
    <FormPage back={edit ? { to: `/ressources/${edit.resource.id}`, label: "Ressource" } : { to: "/ressources", label: "Ressources" }}
      title={edit ? "Modifier la ressource" : "Déposer une ressource"}
      intro={!edit && quota.data ? `${quota.data.used} / ${quota.data.limit} dépôts aujourd'hui.` : undefined}>
      {!edit && (
        <FormSection step={1} title="Le fichier" hint={`PDF, JPG, PNG, Word ou PowerPoint, 20 Mo au plus. Jusqu'à ${MAX_PHOTOS} photos assemblées en un seul PDF, dans l'ordre.`}>
          {uploaded ? (
            <div className="stack">
              <div className="file-row">
                <span className="i-avatar" style={{ width: 36, height: 36 }}><Icon name="file" size={18} /></span>
                <span className="file-row-main"><strong>Fichier reçu</strong><span className="muted small">{uploaded.kind === "Pdf" && uploaded.pageCount ? `PDF de ${uploaded.pageCount} page${uploaded.pageCount > 1 ? "s" : ""}` : uploaded.kind}</span></span>
                <Button variant="secondary" size="small" onClick={() => { setUploaded(null); setPhotos([]); }}>Changer</Button>
              </div>
              {uploaded.existingResources.length > 0 && (
                <Alert kind="warning">
                  <strong>Ce fichier est déjà publié.</strong> Regarde si la ressource existante te convient ; tu peux quand même le publier dans une autre matière.
                  <div className="res-list res-list-compact">{uploaded.existingResources.map((r) => <ResourceRow key={r.id} item={r} showSubject />)}</div>
                </Alert>
              )}
            </div>
          ) : (
            <div className="stack">
              <div className="res-pickers">
                <button type="button" className="res-picker" onClick={() => cameraInput.current?.click()} disabled={photos.length >= MAX_PHOTOS}>
                  <Icon name="camera" size={22} /> Prendre une photo
                </button>
                <button type="button" className="res-picker" onClick={() => photoInput.current?.click()} disabled={photos.length >= MAX_PHOTOS}>
                  <Icon name="plus" size={22} /> Ajouter des photos
                </button>
                <button type="button" className="res-picker" onClick={() => fileInput.current?.click()} disabled={photos.length > 0}>
                  <Icon name="file" size={22} /> Choisir un fichier
                </button>
              </div>
              <input ref={cameraInput} type="file" accept="image/*" capture="environment" hidden onChange={(e) => { addPhotos(e.target.files); e.target.value = ""; }} />
              <input ref={photoInput} type="file" accept="image/*" multiple hidden onChange={(e) => { addPhotos(e.target.files); e.target.value = ""; }} />
              <input ref={fileInput} type="file" accept=".pdf,.jpg,.jpeg,.png,.docx,.pptx,application/pdf,image/jpeg,image/png" hidden
                onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ""; if (f) void send([f]); }} />

              {photos.length > 0 && (
                <>
                  <ol className="photo-list">
                    {photos.map((p, i) => (
                      <li key={p.id}>
                        <img src={p.url} alt={`Page ${i + 1}`} />
                        <span className="photo-num">{i + 1}</span>
                        <div className="photo-actions">
                          <button type="button" className="icon-btn" aria-label="Monter" disabled={i === 0} onClick={() => move(i, -1)}><Icon name="arrowUp" size={16} /></button>
                          <button type="button" className="icon-btn" aria-label="Descendre" disabled={i === photos.length - 1} onClick={() => move(i, 1)}><Icon name="moveDown" size={16} /></button>
                          <button type="button" className="icon-btn" aria-label="Retirer" onClick={() => setPhotos(photos.filter((x) => x.id !== p.id))}><Icon name="x" size={16} /></button>
                        </div>
                      </li>
                    ))}
                  </ol>
                  <Button block loading={progress !== null} onClick={() => void send(photos.map((p) => p.file))}>
                    {photos.length > 1 ? `Assembler les ${photos.length} photos en PDF et envoyer` : "Envoyer la photo"}
                  </Button>
                </>
              )}
              {progress !== null && (
                <div className="upload-progress" role="progressbar" aria-valuenow={Math.round(progress * 100)} aria-valuemin={0} aria-valuemax={100}>
                  <span style={{ width: `${Math.round(progress * 100)}%` }} />
                </div>
              )}
              <ErrorAlert error={uploadError} />
            </div>
          )}
        </FormSection>
      )}

      <form className="form-main" onSubmit={submit}>
        <FormSection step={edit ? undefined : 2} title="Où la ranger ?">
          {!edit && (teacher ? (
            program ? <ScopePicker program={program} level={level || 1} onChange={(p, l) => { setProgram(p); setLevel(l); setSubject(""); }} /> : <Skeleton height={46} radius={10} />
          ) : (
            <label className="field">
              <span>Niveau ({program})</span>
              <select value={level} onChange={(e) => { setLevel(Number(e.target.value)); setSubject(""); }}>
                {ownLevels.map((l) => <option key={l} value={l}>{levelLabel(l)}</option>)}
              </select>
            </label>
          ))}
          <label className="field">
            <span>Matière</span>
            <select value={subject} required onChange={(e) => setSubject(e.target.value)}>
              <option value="" disabled>Choisir dans l'emploi du temps…</option>
              {catalog.data?.subjects.map((s) => <option key={s.key} value={s.key}>{s.name}{s.inTimetable ? "" : " (semestre précédent)"}</option>)}
            </select>
          </label>
        </FormSection>

        <FormSection step={edit ? undefined : 3} title="Le document">
          <fieldset className="field c-fieldset">
            <legend>Type</legend>
            <div className="chips">
              {TYPES.map(([key, label]) => (
                <button key={key} type="button" className="chip" aria-pressed={type === key} onClick={() => setType(key)}>{label}</button>
              ))}
            </div>
          </fieldset>
          {needsExam(type) && (
            <div className="row">
              <TextField label="Année" type="number" inputMode="numeric" min={1990} max={new Date().getFullYear()} required
                value={examYear} onChange={(e) => setExamYear(e.target.value)} placeholder={String(new Date().getFullYear() - 1)} />
              <fieldset className="field c-fieldset">
                <legend>Session</legend>
                <div className="chips">
                  <button type="button" className="chip" aria-pressed={examSession === "Principale"} onClick={() => setExamSession("Principale")}>Principale</button>
                  <button type="button" className="chip" aria-pressed={examSession === "Rattrapage"} onClick={() => setExamSession("Rattrapage")}>Rattrapage</button>
                </div>
              </fieldset>
            </div>
          )}
          <TextField label="Titre" required minLength={3} maxLength={160} value={title} onChange={(e) => setTitle(e.target.value)}
            placeholder="Ex : TD 3 corrigé — intégrales" />
          <label className="field">
            <span>Description (facultatif)</span>
            <textarea rows={3} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />
          </label>
        </FormSection>

        <FormSection step={edit ? undefined : 4} title="Publication">
          <div>
            <Switch checked={anonymous} onChange={setAnonymous} label="Publier anonymement" description="Ton nom n'apparaît pas ; les modérateurs voient quand même le déposant." />
          </div>
          {!edit && (
            <div className="res-rules">
              <strong>Règles de dépôt</strong>
              <ul>
                <li>Pas de livres ni de documents protégés par le droit d'auteur.</li>
                <li>Pas de sujets d'examen qui n'ont pas encore eu lieu.</li>
                <li>Des documents lisibles, dans la bonne matière.</li>
              </ul>
              <ChoiceCard checked={rules} onChange={setRules} title="J'ai lu les règles et mon document les respecte." />
            </div>
          )}
        </FormSection>

        {duplicateId ? (
          <Alert kind="warning">Ce fichier est déjà publié dans cette matière. <Link to={`/ressources/${duplicateId}`}>Voir la ressource existante</Link></Alert>
        ) : <ErrorAlert error={save.error} />}
        <SubmitBar reason={reason}>
          <Link className="btn btn-secondary" to={edit ? `/ressources/${edit.resource.id}` : "/ressources"}>Annuler</Link>
          <Button type="submit" loading={save.isPending} disabled={reason !== null}>{edit ? "Enregistrer" : "Publier"}</Button>
        </SubmitBar>
      </form>
    </FormPage>
  );
}
