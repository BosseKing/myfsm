import "./social.css";
import { useState, type ReactNode } from "react";
import { Link } from "react-router";
import { Icon, type IconName } from "./Icon";
import { Menu, type MenuItem } from "./Menu";
import { openMediaSession } from "../network/media";

/** Initiales d'une personne : « Karim D. » → « KD ». */
export const personInitials = (name: string) =>
  name.split(/[\s.-]+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join("") || "?";

/**
 * Avatar d'une personne : photo (servie par /media avec le cookie média, en cache navigateur) ou, à défaut,
 * initiales sur fond neutre. Rond ; les clubs et groupes ont un avatar carré.
 */
export function PersonAvatar({ name, size = 40, className, url }: { name: string; size?: number; className?: string; url?: string | null }) {
  const [attempt, setAttempt] = useState(0);
  if (url && attempt < 2) {
    return (
      <img key={attempt} className={`p-avatar p-avatar-img${className ? ` ${className}` : ""}`} src={url} alt="" width={size} height={size}
        style={{ width: size, height: size }} loading="lazy" decoding="async"
        // Cookie média expiré : on le renouvelle une fois puis on réessaie ; sinon, initiales.
        onError={() => { if (attempt === 0) void openMediaSession(true).then(() => setAttempt(1)); else setAttempt(2); }} />
    );
  }
  return (
    <span className={`p-avatar${className ? ` ${className}` : ""}`} style={{ width: size, height: size, fontSize: Math.round(size * 0.38) }} aria-hidden>
      {personInitials(name)}
    </span>
  );
}

/** Pastille carrée avec une icône (ex. : ressources dans le fil). */
export function IconAvatar({ icon, size = 40 }: { icon: IconName; size?: number }) {
  return <span className="i-avatar" style={{ width: size, height: size }} aria-hidden><Icon name={icon} size={Math.round(size * 0.5)} /></span>;
}

/**
 * Carte unique du fil (annonce, publication, ressources) :
 * en-tête (avatar, source, auteur · date, menu ⋯) → contenu → compteurs → barre d'actions.
 * Le contenu « média » (images, vidéo) prend toute la largeur de la carte (classe s-media).
 */
export function SocialCard({ avatar, title, subtitle, aside, menu, menuLabel = "Plus d'actions", stats, actions, children, className }: {
  avatar: ReactNode; title: ReactNode; subtitle?: ReactNode; aside?: ReactNode;
  menu?: (MenuItem | false | null | undefined)[]; menuLabel?: string;
  stats?: ReactNode; actions?: ReactNode; children?: ReactNode; className?: string;
}) {
  return (
    <article className={`s-card${className ? ` ${className}` : ""}`}>
      <header className="s-head">
        {avatar}
        <div className="s-head-main">
          <div className="s-title">{title}</div>
          {subtitle && <div className="s-sub">{subtitle}</div>}
        </div>
        {aside}
        {menu && <Menu label={menuLabel} items={menu} />}
      </header>
      {children && <div className="s-content">{children}</div>}
      {stats && <div className="s-stats">{stats}</div>}
      {actions && <div className="s-actions">{actions}</div>}
    </article>
  );
}

/** Bouton (ou lien) de la barre d'actions d'une carte : même largeur pour chaque action. */
export function SocialAction({ icon, to, onClick, active, disabled, children }: {
  icon: IconName; to?: string; onClick?: () => void; active?: boolean; disabled?: boolean; children: ReactNode;
}) {
  const cls = `s-action${active ? " is-active" : ""}`;
  return to
    ? <Link className={cls} to={to}><Icon name={icon} size={18} /> {children}</Link>
    : <button type="button" className={cls} aria-pressed={active} disabled={disabled} onClick={onClick}><Icon name={icon} size={18} /> {children}</button>;
}

/** Lien « ← Clubs » en haut des pages de détail. */
export function BackLink({ to, children }: { to: string; children: ReactNode }) {
  return <Link to={to} className="back-link"><Icon name="arrowLeft" size={18} /> {children}</Link>;
}
