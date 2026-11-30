import "./resources.css";
import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { groupTreeQuery } from "../components/GroupPicker";
import { Icon } from "../components/Icon";
import { formatDate } from "../format";
import { fileLabel, formatLabel, levelLabel, typeLine, TYPES, type ResourceItem, type ResourceType } from "./resources";

/**
 * Ressource en forme de document (bibliothèque) : une feuille A4 au coin plié, avec le type, le titre écrit sur la
 * page et le format en pied de page ; auteur, date et téléchargements sous l'étagère.
 */
export function DocumentCard({ item, showSubject }: { item: ResourceItem; showSubject?: boolean }) {
  return (
    <Link to={`/ressources/${item.id}`} className="doc" aria-label={`${typeLine(item)} : ${item.title}`}>
      <span className="doc-stand">
        <span className="doc-sheet">
          <span className="doc-kind">{typeLine(item)}</span>
          <strong className="doc-title">{item.title}</strong>
          <span className="doc-lines" aria-hidden />
          <span className="doc-foot">
            <span>{formatLabel(item)}</span>
            {item.uploaderIsTeacher && <span className="doc-teacher">Enseignant</span>}
          </span>
        </span>
      </span>
      <span className="doc-caption">
        {showSubject && <span className="doc-subject">{item.subjectName}</span>}
        <span className="doc-meta">{item.uploader} · {formatDate(item.createdAt)}</span>
        <span className="doc-meta doc-downloads"><Icon name="arrowDown" size={14} /> {item.downloadCount}</span>
      </span>
    </Link>
  );
}

/** Étagère de documents : les feuilles posées côte à côte, une planche sous chaque rangée. */
export function DocumentShelf({ items, showSubject }: { items: ResourceItem[]; showSubject?: boolean }) {
  return <div className="doc-shelf">{items.map((i) => <DocumentCard key={i.id} item={i} showSubject={showSubject} />)}</div>;
}

/** Ligne de ressource : titre, type et infos en gris (aucune couleur par type). */
export function ResourceRow({ item, showSubject, status }: { item: ResourceItem; showSubject?: boolean; status?: boolean }) {
  return (
    <Link to={`/ressources/${item.id}`} className="res-row">
      <div className="res-row-main">
        <p className="res-type">{typeLine(item)}{showSubject && <> · {item.subjectName}</>}</p>
        <h3>{item.title}</h3>
        <p className="res-meta">
          <span>{item.uploader}</span>
          {item.uploaderIsTeacher && <span className="res-teacher">Enseignant</span>}
          <span>{formatDate(item.createdAt)}</span>
          <span>{fileLabel(item)}</span>
        </p>
        {status && item.status !== "Visible" && <p className="res-status">{statusLabel(item.status)}</p>}
      </div>
      <div className="res-row-side">
        <span className="res-downloads"><Icon name="arrowDown" size={16} /> {item.downloadCount}</span>
        <Icon name="chevronRight" size={18} />
      </div>
    </Link>
  );
}

export const statusLabel = (s: ResourceItem["status"]) =>
  s === "Masquee" ? "Masquée : en attente de modération (signalements)" : s === "Retiree" ? "Retirée par un modérateur" : s === "Supprimee" ? "Supprimée" : "En ligne";

/** Filtres par type : seul le filtre sélectionné prend la couleur d'accent. */
export function TypeFilter({ value, onChange }: { value: ResourceType | null; onChange: (t: ResourceType | null) => void }) {
  return (
    <div className="chips" role="group" aria-label="Type de ressource">
      <button type="button" className="chip" aria-pressed={value === null} onClick={() => onChange(null)}>Tout</button>
      {TYPES.map(([key, label]) => (
        <button key={key} type="button" className="chip" aria-pressed={value === key} onClick={() => onChange(key)}>{label}</button>
      ))}
    </div>
  );
}

/** Choix de la filière et du niveau (toutes les filières sont consultables). */
export function ScopePicker({ program, level, onChange }: { program: string; level: number; onChange: (program: string, level: number) => void }) {
  const tree = useQuery(groupTreeQuery);
  const programs = tree.data?.programs ?? [];
  const current = programs.find((p) => p.program === program);
  return (
    <div className="scope">
      <label className="field">
        <span className="small">Filière</span>
        <select value={program} onChange={(e) => {
          const next = programs.find((p) => p.program === e.target.value);
          onChange(e.target.value, next?.levels[0]?.level ?? 1);
        }}>
          {programs.map((p) => <option key={p.program} value={p.program}>{p.name !== p.program ? `${p.name} (${p.program})` : p.program}</option>)}
        </select>
      </label>
      <label className="field">
        <span className="small">Niveau</span>
        <select value={level} onChange={(e) => onChange(program, Number(e.target.value))}>
          {(current?.levels ?? [{ level }]).map((l) => <option key={l.level} value={l.level}>{levelLabel(l.level)}</option>)}
        </select>
      </label>
    </div>
  );
}

/** Comptes non vérifiés : accès aux ressources refusé, avec le chemin pour se vérifier. */
export function VerifyGate() {
  return (
    <section className="res-gate">
      <span className="tile-icon"><Icon name="shield" /></span>
      <h2>Les ressources sont réservées aux comptes vérifiés</h2>
      <p className="muted">Confirme ton adresse universitaire (ou demande à ton délégué) pour consulter et partager cours, résumés, TD et examens.</p>
      <Link className="btn" to="/verification">Vérifier mon compte</Link>
    </section>
  );
}
