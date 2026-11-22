import "./feedback.css";
import { useEffect, useRef, useSyncExternalStore, type ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

// ======================= Écran de chargement =======================

/** Écran de chargement plein écran (démarrage de la session) : même rendu que celui d'index.html. */
export function AppLoading() {
  return (
    <div className="app-loading" role="status" aria-label="Chargement de myFsm">
      <img src="/icon.svg" alt="" />
      <b>myFsm</b>
      <i />
    </div>
  );
}

// ======================= Squelettes =======================

/** Bloc gris animé (ligne de texte, avatar, image…). */
export function Skeleton({ width, height = 14, radius, className }: { width?: number | string; height?: number | string; radius?: number | string; className?: string }) {
  return <span className={`sk${className ? ` ${className}` : ""}`} style={{ width, height, borderRadius: radius }} aria-hidden />;
}

/** Squelette d'une carte du fil : en-tête (avatar, deux lignes), texte, barre d'actions. */
export function SkeletonCard({ media }: { media?: boolean }) {
  return (
    <div className="sk-card" aria-hidden>
      <div className="sk-row">
        <Skeleton width={40} height={40} radius="50%" />
        <div className="sk-col"><Skeleton width="45%" /><Skeleton width="30%" height={12} /></div>
      </div>
      <Skeleton width="80%" height={18} />
      <Skeleton width="100%" />
      <Skeleton width="65%" />
      {media && <Skeleton width="100%" height={180} radius={12} />}
      <div className="sk-actions"><Skeleton width="30%" height={20} /><Skeleton width="30%" height={20} /></div>
    </div>
  );
}

/** Liste de cartes en chargement (fil, publications). */
export function SkeletonFeed({ count = 3, label = "Chargement" }: { count?: number; label?: string }) {
  return (
    <div className="sk-feed" role="status" aria-label={label}>
      {Array.from({ length: count }, (_, i) => <SkeletonCard key={i} media={i === 1} />)}
    </div>
  );
}

/** Lignes de liste en chargement (annuaires, tableaux, réglages). */
export function SkeletonRows({ count = 4, avatar = true, label = "Chargement" }: { count?: number; avatar?: boolean; label?: string }) {
  return (
    <div className="sk-rows" role="status" aria-label={label}>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="sk-row sk-line">
          {avatar && <Skeleton width={40} height={40} radius={10} />}
          <div className="sk-col"><Skeleton width={`${60 - (i % 3) * 10}%`} /><Skeleton width="35%" height={12} /></div>
        </div>
      ))}
    </div>
  );
}

/** Grille de cartes en chargement (clubs, matières). */
export function SkeletonGrid({ count = 4, label = "Chargement" }: { count?: number; label?: string }) {
  return (
    <div className="sk-grid" role="status" aria-label={label}>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="sk-card sk-row">
          <Skeleton width={56} height={56} radius={12} />
          <div className="sk-col"><Skeleton width="70%" /><Skeleton width="40%" height={12} /><Skeleton width="90%" height={12} /></div>
        </div>
      ))}
    </div>
  );
}

// ======================= Notifications (toasts) =======================

type Toast = { id: number; message: string; kind: "success" | "error" | "info" };
let toasts: Toast[] = [];
let nextId = 1;
const toastListeners = new Set<() => void>();
const emitToasts = () => toastListeners.forEach((l) => l());

/** Message bref en bas de l'écran (« Signalement envoyé »), qui disparaît seul. */
export function toast(message: string, kind: Toast["kind"] = "success") {
  const id = nextId++;
  toasts = [...toasts, { id, message, kind }].slice(-3);
  emitToasts();
  window.setTimeout(() => { toasts = toasts.filter((t) => t.id !== id); emitToasts(); }, kind === "error" ? 6000 : 3500);
}

export function Toaster() {
  const list = useSyncExternalStore((l) => { toastListeners.add(l); return () => toastListeners.delete(l); }, () => toasts);
  return (
    <div className="toaster" role="status" aria-live="polite">
      {list.map((t) => (
        <div key={t.id} className={`toast toast-${t.kind}`}>
          <Icon name={t.kind === "error" ? "alert" : t.kind === "info" ? "sparkle" : "check"} size={18} />
          <span>{t.message}</span>
          <button type="button" className="toast-close" aria-label="Fermer" onClick={() => { toasts = toasts.filter((x) => x.id !== t.id); emitToasts(); }}>
            <Icon name="x" size={16} />
          </button>
        </div>
      ))}
    </div>
  );
}

// ======================= Boîte de confirmation =======================

type ConfirmRequest = { title: string; message?: ReactNode; confirmLabel?: string; danger?: boolean; resolve: (ok: boolean) => void };
let pending: ConfirmRequest | null = null;
const confirmListeners = new Set<() => void>();
const emitConfirm = () => confirmListeners.forEach((l) => l());

/** Remplace window.confirm : `if (await confirmAction({ title: "Supprimer ?", danger: true })) …` */
export function confirmAction(options: Omit<ConfirmRequest, "resolve">): Promise<boolean> {
  pending?.resolve(false);
  return new Promise((resolve) => { pending = { ...options, resolve }; emitConfirm(); });
}

/** Bouton de confirmation : le verbe de la question (« Quitter ce club ? » → « Quitter »), sinon « Confirmer ». */
const VERBS = ["Supprimer", "Bloquer", "Débloquer", "Retirer", "Quitter", "Suspendre", "Déconnecter", "Transmettre", "Appliquer", "Inverser", "Revenir", "Réactiver", "Valider", "Refuser"];
const verbOf = (title: string) => VERBS.find((v) => title.startsWith(v)) ?? "Confirmer";

export function ConfirmHost() {
  const req = useSyncExternalStore((l) => { confirmListeners.add(l); return () => confirmListeners.delete(l); }, () => pending);
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = dialog.current;
    if (!d) return;
    if (req && !d.open) d.showModal();
    if (!req && d.open) d.close();
  }, [req]);
  const answer = (ok: boolean) => { const r = pending; pending = null; emitConfirm(); r?.resolve(ok); };
  return (
    <dialog ref={dialog} className="confirm" aria-labelledby="confirm-title" onCancel={(e) => { e.preventDefault(); answer(false); }}
      onClick={(e) => { if (e.target === dialog.current) answer(false); }}>
      {req && (
        <div className="confirm-body">
          <h2 id="confirm-title">{req.title}</h2>
          {req.message && <div className="confirm-text">{req.message}</div>}
          <div className="confirm-actions">
            <button type="button" className="btn btn-secondary" onClick={() => answer(false)}>Annuler</button>
            <button type="button" className={`btn${req.danger ? " btn-danger" : ""}`} autoFocus onClick={() => answer(true)}>
              {req.confirmLabel ?? verbOf(req.title)}
            </button>
          </div>
        </div>
      )}
    </dialog>
  );
}

// ======================= État vide =======================

/** État vide : icône, titre, explication et action éventuelle (jamais une page blanche). */
export function EmptyState({ icon = "sparkle", title, children, action }: { icon?: IconName; title: string; children?: ReactNode; action?: ReactNode }) {
  return (
    <div className="empty-state">
      <span className="i-avatar" style={{ width: 52, height: 52 }}><Icon name={icon} size={26} /></span>
      <strong>{title}</strong>
      {children && <p className="muted small">{children}</p>}
      {action}
    </div>
  );
}
