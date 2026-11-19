import "./detail.css";
import { useRef, type ReactNode } from "react";
import { useCurrentUser } from "../auth/session";
import { Icon } from "./Icon";
import { Menu, type MenuItem } from "./Menu";
import { PersonAvatar } from "./Social";

/**
 * Zone de saisie d'un commentaire : avatar, champ qui s'agrandit avec le texte, bouton d'envoi intégré.
 * Ctrl + Entrée (ou ⌘ + Entrée) envoie.
 */
export function CommentComposer({ value, onChange, onSubmit, pending, max = 1000, placeholder = "Écrire un commentaire…" }: {
  value: string; onChange: (v: string) => void; onSubmit: () => void; pending?: boolean; max?: number; placeholder?: string;
}) {
  const user = useCurrentUser();
  const area = useRef<HTMLTextAreaElement>(null);
  const grow = () => { const el = area.current; if (el) { el.style.height = "auto"; el.style.height = `${Math.min(el.scrollHeight, 220)}px`; } };
  const can = value.trim().length > 0 && !pending;
  return (
    <form className="cm-composer" onSubmit={(e) => { e.preventDefault(); if (can) onSubmit(); }}>
      <PersonAvatar name={`${user.firstName} ${user.lastName}`} size={36} />
      <div className="cm-input">
        <label className="sr-only" htmlFor="cm-text">Ton commentaire</label>
        <textarea id="cm-text" ref={area} rows={1} maxLength={max} placeholder={placeholder} value={value}
          onChange={(e) => { onChange(e.target.value); grow(); }}
          onKeyDown={(e) => { if (e.key === "Enter" && (e.ctrlKey || e.metaKey) && can) { e.preventDefault(); onSubmit(); } }} />
        {value.length > max * 0.8 && <span className="cm-count">{value.length}/{max}</span>}
        <button type="submit" className="cm-send" disabled={!can} aria-label="Publier le commentaire">
          {pending ? <span className="spinner" /> : <Icon name="arrowUp" size={18} />}
        </button>
      </div>
    </form>
  );
}

/** Un commentaire : avatar, bulle (nom, rôle, texte), puis date et menu ⋯ (supprimer, signaler). */
export function CommentBubble({ author, badge, time, body, note, menu, footer, children }: {
  author: string; badge?: ReactNode; time: ReactNode; body: string; note?: ReactNode;
  menu?: (MenuItem | false | null | undefined)[]; footer?: ReactNode; children?: ReactNode;
}) {
  return (
    <li className="cm-item">
      <PersonAvatar name={author} size={36} />
      <div className="cm-main">
        <div className="cm-bubble">
          <p className="cm-author"><strong>{author}</strong> {badge}</p>
          {note && <p className="cm-note">{note}</p>}
          <p className="cm-body">{body}</p>
        </div>
        <div className="cm-meta">
          <span>{time}</span>
          {footer}
          {menu && <Menu label="Actions sur le commentaire" items={menu} align="start" />}
        </div>
        {children}
      </div>
    </li>
  );
}

/** Carte « Commentaires (n) » : saisie en haut, puis la liste. */
export function CommentSection({ count, composer, empty, children }: { count: number; composer?: ReactNode; empty?: ReactNode; children?: ReactNode }) {
  return (
    <section className="cm-section" id="commentaires" aria-label="Commentaires">
      <h2>Commentaires{count > 0 && <span className="muted"> · {count}</span>}</h2>
      {composer}
      {count === 0 && empty ? <p className="cm-empty">{empty}</p> : <ul className="cm-list">{children}</ul>}
    </section>
  );
}
