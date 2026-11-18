import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, call } from "../api/client";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon } from "../components/Icon";
import { Alert, Button, ErrorAlert, Loading } from "../components/ui";
import {
  addDaysTunis, attachmentLabel, CATEGORIES, endOfDayTunis, KIND_LABELS, toDayTunis, uploadAttachment, usePublishOptions,
  type AnnouncementCategory, type TargetDto, type TargetKind, type TargetRequest,
} from "./announcements";
import { Markdown } from "./components";

type Attachment = { id: string; name: string; kind: string; sizeBytes: number; pageCount?: number | null };
type Target = TargetRequest & { label: string };

const MAX_FILES = 5;
const sameTarget = (a: TargetRequest, b: TargetRequest) =>
  a.kind === b.kind && (a.program ?? null) === (b.program ?? null) && (a.level ?? null) === (b.level ?? null)
  && (a.section ?? null) === (b.section ?? null) && (a.td ?? null) === (b.td ?? null) && (a.groupId ?? null) === (b.groupId ?? null);
const target = (kind: TargetKind, label: string, f: Partial<TargetRequest> = {}): Target =>
  ({ kind, program: null, level: null, section: null, td: null, groupId: null, ...f, label });
const fromDto = (t: TargetDto): Target => ({ kind: t.kind, program: t.program, level: t.level, section: t.section, td: t.td, groupId: t.groupId, label: t.label });

/** Publier ou modifier une annonce : texte (mise en forme simple), catégorie, cibles, pièces jointes, options. */
export function ComposePage() {
  const { id } = useParams();
  const editing = !!id;
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const options = usePublishOptions();
  const existing = useQuery({
    queryKey: ["announcements", "detail", id],
    queryFn: () => call(api.GET("/api/announcements/{id}", { params: { path: { id: id! } } })),
    enabled: editing,
    retry: false,
  });

  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [preview, setPreview] = useState(false);
  const [category, setCategory] = useState<AnnouncementCategory>("Information");
  const [targets, setTargets] = useState<Target[]>([]);
  const [files, setFiles] = useState<Attachment[]>([]);
  const [important, setImportant] = useState(false);
  const [pinnedUntil, setPinnedUntil] = useState(addDaysTunis(7));
  const [expires, setExpires] = useState(false);
  const [expiresAt, setExpiresAt] = useState(addDaysTunis(14));
  const [commentsEnabled, setCommentsEnabled] = useState(true);
  const [loaded, setLoaded] = useState(!editing);

  useEffect(() => {
    const d = existing.data;
    if (!d || loaded) return;
    setTitle(d.announcement.title);
    setBody(d.body);
    setCategory(d.announcement.category);
    setTargets(d.targetDetails.map(fromDto));
    setFiles(d.attachments.map((f) => ({ id: f.id, name: f.name, kind: f.kind, sizeBytes: f.sizeBytes, pageCount: f.pageCount })));
    setImportant(d.announcement.isImportant && !!d.announcement.pinnedUntil);
    if (d.announcement.pinnedUntil) setPinnedUntil(toDayTunis(d.announcement.pinnedUntil));
    setExpires(!!d.announcement.expiresAt);
    if (d.announcement.expiresAt) setExpiresAt(toDayTunis(d.announcement.expiresAt));
    setCommentsEnabled(d.commentsEnabled);
    setLoaded(true);
  }, [existing.data, loaded]);

  const save = useMutation({
    mutationFn: () => {
      const payload = {
        title, body, category,
        targets: targets.map(({ label: _label, ...t }) => t),
        fileIds: files.map((f) => f.id),
        isImportant: important,
        pinnedUntil: important ? endOfDayTunis(pinnedUntil) : null,
        expiresAt: expires ? endOfDayTunis(expiresAt) : null,
        commentsEnabled,
      };
      return editing
        ? call(api.PUT("/api/announcements/{id}", { params: { path: { id: id! } }, body: payload }))
        : call(api.POST("/api/announcements", { body: payload }));
    },
    onSuccess: (d) => {
      void queryClient.invalidateQueries({ queryKey: ["announcements"] });
      void queryClient.invalidateQueries({ queryKey: ["feed"] });
      navigate(`/annonces/${d.announcement.id}`, { replace: true });
    },
  });

  if (options.isPending || (editing && !loaded && !existing.isError)) return <main className="page"><Loading /></main>;
  if (options.isError) return <main className="page"><ErrorAlert error={options.error} /></main>;
  if (existing.isError) return <main className="page"><ErrorAlert error={existing.error} /></main>;
  const o = options.data;
  if (!o.canPublish) {
    return (
      <main className="page page-narrow-md">
        <Alert kind="info">Les annonces sont publiées par l'administration, les enseignants et les délégués. Tu peux commenter celles qui te concernent.</Alert>
        <Link to="/">Retour au fil</Link>
      </main>
    );
  }

  const pinBlocked = important && o.maxActivePins != null && o.activePins >= o.maxActivePins && !(editing && existing.data?.announcement.isPinned);
  const valid = title.trim().length >= 3 && body.trim().length > 0 && targets.length > 0 && !pinBlocked;

  return (
    <main className="page page-narrow-md">
      <p className="home-date"><Link to="/">Fil</Link></p>
      <h1>{editing ? "Modifier l'annonce" : "Publier une annonce"}</h1>
      {editing && <p className="muted small">La version actuelle sera gardée dans l'historique, visible par les lecteurs.</p>}

      <form className="form compose" onSubmit={(e) => { e.preventDefault(); if (valid) save.mutate(); }}>
        <label className="field">
          <span>Titre</span>
          <input required minLength={3} maxLength={150} value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Ex. : TP de chimie déplacé à jeudi" />
        </label>

        <BodyEditor value={body} onChange={setBody} preview={preview} setPreview={setPreview} />

        <fieldset className="field">
          <legend>Catégorie</legend>
          <div className="chips">
            {CATEGORIES.map(([key, label]) => (
              <button key={key} type="button" className="chip" aria-pressed={category === key} onClick={() => setCategory(key)}>{label}</button>
            ))}
          </div>
        </fieldset>

        <fieldset className="field">
          <legend>Qui doit la voir ?</legend>
          {o.anyTarget
            ? <TargetPicker targets={targets} setTargets={setTargets} canTargetFac={o.canTargetFac} />
            : <DelegateTargets suggested={o.suggested} targets={targets} setTargets={setTargets} />}
        </fieldset>

        <Attachments files={files} setFiles={setFiles} />

        <fieldset className="field compose-options">
          <legend>Options</legend>
          <label className="check">
            <input type="checkbox" checked={important} onChange={(e) => setImportant(e.target.checked)} />
            <span><strong>Important</strong> : épinglée en haut du fil jusqu'à une date choisie (30 jours au plus).</span>
          </label>
          {important && (
            <label className="field compose-date">
              <span className="small">Épinglée jusqu'au</span>
              <input type="date" required value={pinnedUntil} min={addDaysTunis(0)} max={addDaysTunis(30)} onChange={(e) => setPinnedUntil(e.target.value)} />
            </label>
          )}
          {pinBlocked && (
            <Alert kind="warning">Tu as déjà une annonce épinglée. Un délégué ne peut en épingler qu'une à la fois : retire l'option « Important » de l'autre annonce.</Alert>
          )}
          <label className="check">
            <input type="checkbox" checked={expires} onChange={(e) => setExpires(e.target.checked)} />
            <span>Retirer du fil après une date (l'annonce reste consultable).</span>
          </label>
          {expires && (
            <label className="field compose-date">
              <span className="small">Disparaît du fil après le</span>
              <input type="date" required value={expiresAt} min={addDaysTunis(0)} onChange={(e) => setExpiresAt(e.target.value)} />
            </label>
          )}
          <label className="check">
            <input type="checkbox" checked={commentsEnabled} onChange={(e) => setCommentsEnabled(e.target.checked)} />
            <span>Autoriser les commentaires</span>
          </label>
        </fieldset>

        <ErrorAlert error={save.error} />
        <div className="actions">
          <Button type="submit" disabled={!valid} loading={save.isPending}>{editing ? "Enregistrer" : "Publier"}</Button>
          <Link className="btn btn-secondary" to={editing ? `/annonces/${id}` : "/"}>Annuler</Link>
        </div>
        {targets.length === 0 && <p className="muted small">Choisis au moins une cible pour publier.</p>}
      </form>
    </main>
  );
}

/** Texte avec barre « Gras · Liste · Lien » et aperçu du rendu. */
function BodyEditor({ value, onChange, preview, setPreview }: {
  value: string; onChange: (v: string) => void; preview: boolean; setPreview: (v: boolean) => void;
}) {
  const ref = useRef<HTMLTextAreaElement>(null);
  const edit = (transform: (selected: string) => string) => {
    const el = ref.current;
    if (!el) return;
    const { selectionStart: start, selectionEnd: end } = el;
    const replaced = transform(value.slice(start, end));
    onChange(value.slice(0, start) + replaced + value.slice(end));
    requestAnimationFrame(() => { el.focus(); el.setSelectionRange(start, start + replaced.length); });
  };
  const bold = () => edit((s) => `**${s || "texte en gras"}**`);
  const list = () => edit((s) => (s || "élément").split("\n").map((l) => (l.startsWith("- ") ? l : `- ${l}`)).join("\n"));
  const link = () => {
    const url = prompt("Adresse du lien (https://…)");
    if (url && /^https?:\/\//i.test(url.trim())) edit((s) => `[${s || "lien"}](${url.trim()})`);
  };
  return (
    <div className="field">
      <div className="editor-head">
        <span id="body-label">Texte</span>
        <div className="tabs editor-tabs" role="group" aria-label="Mode">
          <button type="button" aria-pressed={!preview} onClick={() => setPreview(false)}>Écrire</button>
          <button type="button" aria-pressed={preview} onClick={() => setPreview(true)}>Aperçu</button>
        </div>
      </div>
      {preview ? (
        <div className="editor-preview">{value.trim() ? <Markdown source={value} /> : <p className="muted">Rien à afficher.</p>}</div>
      ) : (
        <>
          <div className="editor-tools" role="toolbar" aria-label="Mise en forme">
            <button type="button" onClick={bold}><strong>G</strong> Gras</button>
            <button type="button" onClick={list}>• Liste</button>
            <button type="button" onClick={link}>Lien</button>
          </div>
          <textarea ref={ref} aria-labelledby="body-label" rows={8} maxLength={5000} required value={value} onChange={(e) => onChange(e.target.value)}
            placeholder={"Bonjour à tous,\n\n- **Quoi** : …\n- **Quand** : …"} />
          <span className="hint">{value.length}/5000 · **gras**, listes avec « - », liens [texte](https://…)</span>
        </>
      )}
    </div>
  );
}

/** Délégué : seulement les cibles qui contiennent sa classe (sa classe, son TD, sa section, son niveau). */
function DelegateTargets({ suggested, targets, setTargets }: { suggested: TargetDto[]; targets: Target[]; setTargets: (t: Target[]) => void }) {
  const toggle = (t: TargetDto, on: boolean) =>
    setTargets(on ? [...targets, fromDto(t)] : targets.filter((x) => !sameTarget(x, fromDto(t))));
  return (
    <div className="target-checks">
      {suggested.map((t) => (
        <label key={t.label} className="check">
          <input type="checkbox" checked={targets.some((x) => sameTarget(x, fromDto(t)))} onChange={(e) => toggle(t, e.target.checked)} />
          <span><strong>{KIND_LABELS[t.kind].replace(/^Une? /, "").replace(/^./, (c) => c.toUpperCase())}</strong> · {t.label}</span>
        </label>
      ))}
      <p className="hint">En tant que délégué, tu publies pour ta classe, ton TD, ta section ou ton niveau.</p>
    </div>
  );
}

/** Enseignant / admin : portée, puis filière, niveau, section, TD ou classe (arbre des classes EduPage). */
function TargetPicker({ targets, setTargets, canTargetFac }: { targets: Target[]; setTargets: (t: Target[]) => void; canTargetFac: boolean }) {
  const tree = useQuery(groupTreeQuery);
  const programs = tree.data?.programs ?? [];
  const kinds = (Object.keys(KIND_LABELS) as TargetKind[]).filter((k) => k !== "Fac" || canTargetFac);
  const [kind, setKind] = useState<TargetKind>(kinds.includes("Niveau") ? "Niveau" : kinds[0]!);
  const [program, setProgram] = useState("");
  const [level, setLevel] = useState<number | null>(null);
  const [section, setSection] = useState("");
  const [td, setTd] = useState<number | null>(null);
  const [groupId, setGroupId] = useState("");

  const p = programs.find((x) => x.program === program) ?? programs[0];
  const l = p?.levels.find((x) => x.level === level) ?? p?.levels[0];
  const sections = [...new Set((l?.tds ?? []).map((t) => t.section).filter((s): s is string => !!s))];
  const tds = (l?.tds ?? []).filter((t) => t.td != null);
  const classes = (l?.tds ?? []).flatMap((t) => t.tps);
  const s = sections.includes(section) ? section : sections[0];
  const tdValue = tds.some((t) => t.td === td) ? td : tds[0]?.td ?? null;
  const g = classes.find((c) => c.groupId === groupId) ?? classes[0];

  const build = (): Target | null => {
    if (kind === "Fac") return target(kind, "Toute la fac");
    if (!p) return null;
    if (kind === "Filiere") return target(kind, p.program, { program: p.program });
    if (!l) return null;
    if (kind === "Niveau") return target(kind, `${p.program} ${l.level}`, { program: p.program, level: l.level });
    if (kind === "Section") return s ? target(kind, `${p.program} ${l.level} · Section ${s}`, { program: p.program, level: l.level, section: s }) : null;
    if (kind === "Td") return tdValue != null ? target(kind, `${p.program} ${l.level} · TD ${tdValue}`, { program: p.program, level: l.level, td: tdValue }) : null;
    return g ? target(kind, g.fullName, { groupId: g.groupId }) : null;
  };
  const candidate = build();
  const add = () => candidate && !targets.some((t) => sameTarget(t, candidate)) && setTargets([...targets, candidate]);

  return (
    <div className="target-picker">
      {targets.length > 0 && (
        <ul className="target-list">
          {targets.map((t, i) => (
            <li key={i}>
              <span>{t.label}</span>
              <button type="button" className="icon-btn" aria-label={`Retirer ${t.label}`} onClick={() => setTargets(targets.filter((_, j) => j !== i))}>
                <Icon name="x" size={16} />
              </button>
            </li>
          ))}
        </ul>
      )}
      <div className="target-row">
        <label className="field">
          <span className="small">Portée</span>
          <select value={kind} onChange={(e) => setKind(e.target.value as TargetKind)}>
            {kinds.map((k) => <option key={k} value={k}>{KIND_LABELS[k]}</option>)}
          </select>
        </label>
        {kind !== "Fac" && (
          <label className="field">
            <span className="small">Filière</span>
            <select value={p?.program ?? ""} onChange={(e) => { setProgram(e.target.value); setLevel(null); }}>
              {programs.map((x) => <option key={x.program} value={x.program}>{x.name !== x.program ? `${x.program} · ${x.name}` : x.program}</option>)}
            </select>
          </label>
        )}
        {kind !== "Fac" && kind !== "Filiere" && (
          <label className="field">
            <span className="small">Niveau</span>
            <select value={l?.level ?? ""} onChange={(e) => setLevel(Number(e.target.value))}>
              {(p?.levels ?? []).map((x) => <option key={x.level} value={x.level}>{x.level}{x.level === 1 ? "re" : "e"} année</option>)}
            </select>
          </label>
        )}
        {kind === "Section" && (
          sections.length ? (
            <label className="field">
              <span className="small">Section</span>
              <select value={s} onChange={(e) => setSection(e.target.value)}>{sections.map((x) => <option key={x} value={x}>{x}</option>)}</select>
            </label>
          ) : <p className="hint">Pas de section à ce niveau.</p>
        )}
        {kind === "Td" && (
          tds.length ? (
            <label className="field">
              <span className="small">Groupe de TD</span>
              <select value={tdValue ?? ""} onChange={(e) => setTd(Number(e.target.value))}>
                {tds.map((t) => <option key={t.td!} value={t.td!}>TD {t.td}{t.section ? ` (section ${t.section})` : ""}</option>)}
              </select>
            </label>
          ) : <p className="hint">Pas de groupe de TD à ce niveau.</p>
        )}
        {kind === "Classe" && (
          <label className="field">
            <span className="small">Classe</span>
            <select value={g?.groupId ?? ""} onChange={(e) => setGroupId(e.target.value)}>
              {classes.map((c) => <option key={c.groupId} value={c.groupId}>{c.fullName}</option>)}
            </select>
          </label>
        )}
        <Button type="button" variant="secondary" disabled={!candidate || targets.length >= 20} onClick={add}><Icon name="plus" size={16} /> Ajouter</Button>
      </div>
    </div>
  );
}

function Attachments({ files, setFiles }: { files: Attachment[]; setFiles: (f: Attachment[]) => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const [error, setError] = useState<unknown>(null);
  const pick = async (list: FileList | null) => {
    if (!list?.length) return;
    setError(null);
    let current = files;
    try {
      for (const file of Array.from(list).slice(0, MAX_FILES - files.length)) {
        setProgress(0);
        const r = await uploadAttachment(file, setProgress);
        current = [...current, { id: r.fileId, name: r.name, kind: r.kind, sizeBytes: r.sizeBytes, pageCount: r.pageCount }];
        setFiles(current);
      }
    } catch (e) {
      setError(e);
    } finally {
      setProgress(null);
      if (input.current) input.current.value = "";
    }
  };
  return (
    <fieldset className="field">
      <legend>Pièces jointes <span className="muted small">(facultatif, {MAX_FILES} au plus)</span></legend>
      {files.length > 0 && (
        <ul className="target-list file-list">
          {files.map((f) => (
            <li key={f.id}>
              <Icon name="file" size={16} />
              <span>{f.name} <span className="muted small">· {attachmentLabel(f)}</span></span>
              <button type="button" className="icon-btn" aria-label={`Retirer ${f.name}`} onClick={() => setFiles(files.filter((x) => x.id !== f.id))}>
                <Icon name="x" size={16} />
              </button>
            </li>
          ))}
        </ul>
      )}
      {progress !== null && <div className="upload-progress" aria-label="Envoi en cours"><span style={{ width: `${Math.round(progress * 100)}%` }} /></div>}
      {files.length < MAX_FILES && (
        <div>
          <input ref={input} type="file" multiple hidden accept=".pdf,.jpg,.jpeg,.png,.docx,.pptx,image/*,application/pdf"
            onChange={(e) => void pick(e.target.files)} />
          <Button type="button" variant="secondary" size="small" disabled={progress !== null} onClick={() => input.current?.click()}>
            <Icon name="file" size={16} /> Ajouter un fichier
          </Button>
          <span className="hint"> PDF, JPG, PNG, DOCX, PPTX · 20 Mo au plus</span>
        </div>
      )}
      <ErrorAlert error={error} />
    </fieldset>
  );
}
