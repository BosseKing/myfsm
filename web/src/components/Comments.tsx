import "./detail.css";
import { useEffect, useRef, type ReactNode } from "react";
import { Link } from "react-router";
import { useQueryClient } from "@tanstack/react-query";
import { useCurrentUser } from "../auth/session";
import { Icon } from "./Icon";
import { Menu, type MenuItem } from "./Menu";
import { PersonAvatar } from "./Social";

/**
 * Zone de saisie d'un commentaire (ou d'une réponse) : avatar, champ qui s'agrandit avec le texte, bouton d'envoi
 * intégré. Ctrl + Entrée (ou ⌘ + Entrée) envoie ; Échap annule une réponse.
 */
export function CommentComposer({ value, onChange, onSubmit, onCancel, pending, max = 1000, placeholder = "Écrire un commentaire…", autoFocus, small }: {
  value: string; onChange: (v: string) => void; onSubmit: () => void; onCancel?: () => void; pending?: boolean; max?: number;
  placeholder?: string; autoFocus?: boolean; small?: boolean;
}) {
  const user = useCurrentUser();
  // Ma photo (déjà chargée par le menu « Moi ») : jamais de requête ici.
  const me = useQueryClient().getQueryData<{ avatarSmallUrl?: string | null }>(["network", "me"]);
  const area = useRef<HTMLTextAreaElement>(null);
  useEffect(() => { if (autoFocus) area.current?.focus(); }, [autoFocus]);
  const grow = () => { const el = area.current; if (el) { el.style.height = "auto"; el.style.height = `${Math.min(el.scrollHeight, 220)}px`; } };
  const can = value.trim().length > 0 && !pending;
  return (
    <form className={`cm-composer${small ? " is-small" : ""}`} onSubmit={(e) => { e.preventDefault(); if (can) onSubmit(); }}>
      <PersonAvatar name={`${user.firstName} ${user.lastName}`} url={me?.avatarSmallUrl} size={small ? 28 : 36} />
      <div className="cm-input">
        <textarea ref={area} rows={1} maxLength={max} placeholder={placeholder} aria-label={placeholder} value={value}
          onChange={(e) => { onChange(e.target.value); grow(); }}
          onKeyDown={(e) => {
            if (e.key === "Enter" && (e.ctrlKey || e.metaKey) && can) { e.preventDefault(); onSubmit(); }
            if (e.key === "Escape" && onCancel) { e.preventDefault(); onCancel(); }
          }} />
        {value.length > max * 0.8 && <span className="cm-count">{value.length}/{max}</span>}
        <button type="submit" className="cm-send" disabled={!can} aria-label="Publier">
          {pending ? <span className="spinner" /> : <Icon name="arrowUp" size={18} />}
        </button>
      </div>
      {onCancel && <button type="button" className="btn-link small cm-cancel" onClick={onCancel}>Annuler</button>}
    </form>
  );
}

/** Un commentaire : avatar, bulle (nom, rôle, texte), puis date, « Répondre » et menu ⋯ ; réponses en dessous. */
export function CommentBubble({ author, badge, time, body, note, menu, footer, onReply, reply, children, avatarUrl, profile }: {
  author: string; badge?: ReactNode; time: ReactNode; body: string; note?: ReactNode; avatarUrl?: string | null; profile?: string | null;
  menu?: (MenuItem | false | null | undefined | "" | 0)[]; footer?: ReactNode; onReply?: () => void; reply?: boolean; children?: ReactNode;
}) {
  return (
    <li className={`cm-item${reply ? " is-reply" : ""}`}>
      {profile
        ? <Link to={profile} tabIndex={-1} aria-hidden><PersonAvatar name={author} url={avatarUrl} size={reply ? 28 : 36} /></Link>
        : <PersonAvatar name={author} url={avatarUrl} size={reply ? 28 : 36} />}
      <div className="cm-main">
        <div className="cm-bubble">
          <p className="cm-author">{profile ? <Link to={profile} className="cm-author-link"><strong>{author}</strong></Link> : <strong>{author}</strong>} {badge}</p>
          {note && <p className="cm-note">{note}</p>}
          <p className="cm-body">{body}</p>
        </div>
        <div className="cm-meta">
          <span>{time}</span>
          {onReply && <button type="button" className="cm-reply-btn" onClick={onReply}>Répondre</button>}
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

/**
 * Regroupe les commentaires en fils (un seul niveau) : chaque commentaire d'origine suivi de ses réponses.
 * Une réponse dont le commentaire d'origine n'est plus visible s'affiche comme un commentaire à part entière.
 */
export function buildThreads<T extends { id: string; parentId?: string | null }>(list: T[]) {
  const ids = new Set(list.map((c) => c.id));
  const roots = list.filter((c) => !c.parentId || !ids.has(c.parentId));
  return roots.map((root) => ({ root, replies: list.filter((c) => c.parentId === root.id) }));
}

/** Fil d'un commentaire : réponses en retrait et zone de réponse ouverte sous le fil. */
export function ReplyList({ children, composer }: { children?: ReactNode; composer?: ReactNode }) {
  if (!children && !composer) return null;
  return (
    <ul className="cm-replies">
      {children}
      {composer && <li className="cm-reply-composer">{composer}</li>}
    </ul>
  );
}
