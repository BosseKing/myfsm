import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { Link } from "react-router";
import { Icon, type IconName } from "./Icon";

export type MenuItem = {
  label: string;
  icon?: IconName;
  /** Lien interne… */
  to?: string;
  /** …ou action. */
  onSelect?: () => void;
  danger?: boolean;
};

/**
 * Menu déroulant (⋯, menu avatar) : s'ouvre au clic, se ferme au clic extérieur, avec Échap ou après un choix.
 * Les actions secondaires (Signaler, Quitter, Supprimer, Déconnexion) y sont rangées.
 */
export function Menu({ label, trigger, items, header, align = "end", className }: {
  label: string; trigger?: ReactNode; items: (MenuItem | false | null | undefined | "" | 0)[]; header?: ReactNode;
  align?: "start" | "end"; className?: string;
}) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const id = useId();
  const visible = items.filter(Boolean) as MenuItem[];

  useEffect(() => {
    if (!open) return;
    const close = (e: Event) => { if (root.current && !root.current.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    document.addEventListener("pointerdown", close);
    document.addEventListener("keydown", esc);
    return () => { document.removeEventListener("pointerdown", close); document.removeEventListener("keydown", esc); };
  }, [open]);

  if (visible.length === 0 && !header) return null;
  return (
    <div className={`menu${className ? ` ${className}` : ""}`} ref={root}>
      <button type="button" className={trigger ? "menu-trigger" : "icon-btn menu-dots"} aria-label={label} aria-haspopup="menu"
        aria-expanded={open} aria-controls={id} onClick={() => setOpen(!open)}>
        {trigger ?? <Icon name="more" size={20} />}
      </button>
      {open && (
        <div id={id} role="menu" className={`menu-panel menu-${align}`}>
          {header}
          {visible.map((item) => {
            const content = <>{item.icon && <Icon name={item.icon} size={18} />}<span>{item.label}</span></>;
            const cls = `menu-item${item.danger ? " menu-danger" : ""}`;
            return item.to
              ? <Link key={item.label} role="menuitem" className={cls} to={item.to} onClick={() => setOpen(false)}>{content}</Link>
              : <button key={item.label} type="button" role="menuitem" className={cls} onClick={() => { setOpen(false); item.onSelect?.(); }}>{content}</button>;
          })}
        </div>
      )}
    </div>
  );
}
