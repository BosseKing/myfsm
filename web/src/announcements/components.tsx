import "../resources/resources.css";
import "./announcements.css";
import { useId, useState, type ReactNode } from "react";
import { Modal } from "../components/Modal";
import { Link } from "react-router";
import { Icon } from "../components/Icon";
import { IconAvatar, PersonAvatar, SocialAction, SocialCard } from "../components/Social";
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

/**
 * Carte d'annonce (fil, mes annonces) au format unique du fil : auteur et rôle en en-tête,
 * catégorie · cibles · date en gris, titre et extrait, compteurs, puis l'action « Commenter ».
 */
export function AnnouncementCard({ a, isNew, showStatus }: { a: AnnouncementSummary; isNew?: boolean; showStatus?: boolean }) {
  const to = `/annonces/${a.id}`;
  const stats = [
    a.isPinned && a.pinnedUntil && <span key="pin"><Icon name="pin" size={15} /> Épinglée jusqu'au {new Date(a.pinnedUntil).toLocaleDateString("fr-FR", { day: "numeric", month: "long" })}</span>,
    a.attachmentCount > 0 && <span key="files"><Icon name="file" size={15} /> {a.attachmentCount} pièce{a.attachmentCount > 1 ? "s" : ""} jointe{a.attachmentCount > 1 ? "s" : ""}</span>,
    a.commentCount > 0 && <span key="comments">{a.commentCount} commentaire{a.commentCount > 1 ? "s" : ""}</span>,
  ].filter(Boolean);
  return (
    <SocialCard
      avatar={<PersonAvatar name={a.authorName} />}
      title={<>{a.authorName} <RoleBadge role={a.authorRole} /></>}
      subtitle={<><span>{categoryLabel(a.category)}</span><span className="ann-targets">{a.targets.join(", ")}</span><span>{formatRelative(a.createdAt)}{a.editedAt && " · modifiée"}</span></>}
      aside={isNew ? <NewBadge /> : undefined}
      stats={stats.length > 0 ? stats : undefined}
      actions={<><SocialAction icon="feed" to={to}>Lire</SocialAction><SocialAction icon="chat" to={`${to}#commentaires`}>Commenter</SocialAction></>}
    >
      <h3><Link to={to}>{a.title}</Link></h3>
      {a.excerpt && <p className="s-excerpt">{a.excerpt}</p>}
      {showStatus && a.status === "Retiree" && <p className="ann-status">Retirée par l'administration</p>}
      {showStatus && a.status === "Visible" && a.isExpired && <p className="ann-status">Expirée : n'apparaît plus dans le fil</p>}
    </SocialCard>
  );
}

/** « 5 nouvelles ressources en Algèbre 1 » au format unique du fil, avec un lien vers la matière. */
export function ResourceGroupRow({ item }: { item: FeedItem }) {
  const g = item.resources!;
  const label = `${g.count} ${g.count > 1 ? "nouvelles ressources" : "nouvelle ressource"} en ${g.subjectName}`;
  const to = `/ressources/matiere/${g.subjectKey}?filiere=${g.program}&niveau=${g.level}`;
  return (
    <SocialCard
      avatar={<IconAvatar icon="book" />}
      title="Ressources"
      subtitle={<><span>{g.program} {levelLabel(g.level)}</span><span>{formatRelative(item.at)}</span></>}
      aside={item.isNew ? <NewBadge /> : undefined}
      actions={<SocialAction icon="arrowRight" to={to}>Voir les ressources</SocialAction>}
    >
      <h3><Link to={to}>{label}</Link></h3>
      <p className="s-excerpt">{g.latestTitles.join(" · ")}</p>
    </SocialCard>
  );
}

/** Signalement (annonce, publication, commentaire) : fenêtre modale avec le motif et une précision facultative. */
export function ReportBox({ title, onSubmit, onCancel, pending, error, reasons = CONTENT_REASONS }: {
  title: string; pending: boolean; error: unknown;
  onSubmit: (reason: ReportReason, comment: string | null) => void; onCancel: () => void;
  reasons?: readonly (readonly [ReportReason, string])[];
}) {
  const [reason, setReason] = useState<ReportReason>(reasons[0]![0]);
  const [comment, setComment] = useState("");
  const formId = useId();
  return (
    <Modal title={title} onClose={onCancel}
      footer={<>
        <Button type="button" variant="secondary" onClick={onCancel}>Annuler</Button>
        <Button type="submit" form={formId} loading={pending}>Envoyer le signalement</Button>
      </>}>
      <form id={formId} className="form" onSubmit={(e) => { e.preventDefault(); onSubmit(reason, comment.trim() || null); }}>
        <fieldset className="choice-list">
          <legend className="muted small">Pourquoi signales-tu ce contenu ?</legend>
          {reasons.map(([key, label]) => (
            <label key={key} className="choice"><input type="radio" name="reason" checked={reason === key} onChange={() => setReason(key)} /> {label}</label>
          ))}
        </fieldset>
        <label className="field">
          <span>Précision (facultatif)</span>
          <textarea rows={2} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} />
        </label>
        <p className="muted small">Ton signalement reste anonyme pour l'auteur.</p>
        <ErrorAlert error={error} />
      </form>
    </Modal>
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
