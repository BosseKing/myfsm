import "../resources/resources.css";
import "./announcements.css";
import { useState, type ReactNode } from "react";
import { Link } from "react-router";
import { Icon } from "../components/Icon";
import { Button, ErrorAlert } from "../components/ui";
import { levelLabel } from "../resources/resources";
import {
  categoryLabel, CONTENT_REASONS, formatRelative, roleBadge,
  type AnnouncementSummary, type AuthorRole, type FeedItem, type ReportReason,
} from "./announcements";
import { parseBlocks, type Inline } from "./markdown";

/** Rendu du Markdown limité : uniquement des éléments React (jamais de HTML injecté). */
export function Markdown({ source }: { source: string }) {
  return (
    <div className="md">
      {parseBlocks(source).map((block, i) =>
        block.kind === "paragraph" ? (
          <p key={i}>{block.lines.map((line, j) => <span key={j}>{j > 0 && <br />}<InlineNodes nodes={line} /></span>)}</p>
        ) : block.ordered ? (
          <ol key={i}>{block.items.map((item, j) => <li key={j}><InlineNodes nodes={item} /></li>)}</ol>
        ) : (
          <ul key={i}>{block.items.map((item, j) => <li key={j}><InlineNodes nodes={item} /></li>)}</ul>
        ),
      )}
    </div>
  );
}

function InlineNodes({ nodes }: { nodes: Inline[] }) {
  return (
    <>
      {nodes.map((n, i) =>
        n.kind === "text" ? <span key={i}>{n.text}</span>
          : n.kind === "bold" ? <strong key={i}><InlineNodes nodes={n.children} /></strong>
            : <a key={i} href={n.href} target="_blank" rel="noopener noreferrer nofollow">{n.text}</a>,
      )}
    </>
  );
}

/** Badge de rôle, au trait gris (comme « Enseignant » dans les ressources). */
export function RoleBadge({ role }: { role: AuthorRole | string }) {
  const label = roleBadge(role);
  return label ? <span className="role-badge">{label}</span> : null;
}

export function NewBadge() {
  return <span className="new-badge">Nouveau</span>;
}

/** Carte d'annonce (fil, mes annonces) : catégorie et cibles en gris, titre, extrait, auteur. */
export function AnnouncementCard({ a, isNew, showStatus }: { a: AnnouncementSummary; isNew?: boolean; showStatus?: boolean }) {
  return (
    <Link to={`/annonces/${a.id}`} className="ann-card">
      <p className="ann-line">
        <span>{categoryLabel(a.category)}</span>
        <span aria-hidden>·</span>
        <span className="ann-targets">{a.targets.join(", ")}</span>
        {isNew && <NewBadge />}
      </p>
      <h3>{a.title}</h3>
      {a.excerpt && <p className="ann-excerpt">{a.excerpt}</p>}
      <p className="ann-meta">
        <span className="ann-author">{a.authorName} <RoleBadge role={a.authorRole} /></span>
        <span>{formatRelative(a.createdAt)}{a.editedAt && " · modifiée"}</span>
        {a.attachmentCount > 0 && <span className="ann-count"><Icon name="file" size={15} /> {a.attachmentCount}</span>}
        {a.commentCount > 0 && <span className="ann-count"><Icon name="chat" size={15} /> {a.commentCount}</span>}
      </p>
      {a.isPinned && a.pinnedUntil && (
        <p className="ann-pin"><Icon name="pin" size={15} /> Épinglée jusqu'au {new Date(a.pinnedUntil).toLocaleDateString("fr-FR", { day: "numeric", month: "long" })}</p>
      )}
      {showStatus && a.status === "Retiree" && <p className="ann-status">Retirée par l'administration</p>}
      {showStatus && a.status === "Visible" && a.isExpired && <p className="ann-status">Expirée : n'apparaît plus dans le fil</p>}
    </Link>
  );
}

/** « 5 nouvelles ressources en Algèbre 1 » : lien vers la page de la matière. */
export function ResourceGroupRow({ item }: { item: FeedItem }) {
  const g = item.resources!;
  const label = `${g.count} ${g.count > 1 ? "nouvelles ressources" : "nouvelle ressource"} en ${g.subjectName}`;
  return (
    <Link to={`/ressources/matiere/${g.subjectKey}?filiere=${g.program}&niveau=${g.level}`} className="feed-res">
      <span className="feed-res-icon"><Icon name="book" /></span>
      <span className="feed-res-main">
        <span className="ann-line">
          <span>Ressources</span><span aria-hidden>·</span><span>{g.program} {levelLabel(g.level)}</span>
          {item.isNew && <NewBadge />}
        </span>
        <strong>{label}</strong>
        <span className="feed-res-titles">{g.latestTitles.join(" · ")}</span>
        <span className="ann-meta">{formatRelative(item.at)}</span>
      </span>
      <Icon name="chevronRight" size={18} />
    </Link>
  );
}

/** Signalement (annonce ou commentaire) : motif et précision facultative. */
export function ReportBox({ title, onSubmit, onCancel, pending, error }: {
  title: string; pending: boolean; error: unknown;
  onSubmit: (reason: ReportReason, comment: string | null) => void; onCancel: () => void;
}) {
  const [reason, setReason] = useState<ReportReason>("HorsSujet");
  const [comment, setComment] = useState("");
  return (
    <form className="card form report-box" onSubmit={(e) => { e.preventDefault(); onSubmit(reason, comment.trim() || null); }}>
      <h2>{title}</h2>
      <fieldset className="radio-list">
        <legend className="sr-only">Motif</legend>
        {CONTENT_REASONS.map(([key, label]) => (
          <label key={key}><input type="radio" name="reason" checked={reason === key} onChange={() => setReason(key)} /> {label}</label>
        ))}
      </fieldset>
      <label className="field">
        <span>Précision (facultatif)</span>
        <textarea rows={2} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} />
      </label>
      <ErrorAlert error={error} />
      <div className="actions">
        <Button type="submit" size="small" loading={pending}>Envoyer</Button>
        <Button type="button" variant="secondary" size="small" onClick={onCancel}>Annuler</Button>
      </div>
    </form>
  );
}

/** Comptes non vérifiés : écran d'invitation à se vérifier. */
export function VerifyGate({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="gate">
      <span className="gate-icon"><Icon name="shield" /></span>
      <h2>{title}</h2>
      <p className="muted">{children}</p>
      <Link className="btn" to="/verification">Vérifier mon compte</Link>
    </section>
  );
}
