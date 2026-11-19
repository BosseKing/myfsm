import { useEffect, useRef, type ReactNode } from "react";
import { Icon } from "./Icon";

/**
 * Fenêtre modale (dialog natif) : centrée sur ordinateur, en bas de l'écran sur téléphone.
 * Se ferme avec Échap, la croix ou un clic sur le fond.
 */
export function Modal({ title, onClose, children, footer }: { title: string; onClose: () => void; children: ReactNode; footer?: ReactNode }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = dialog.current;
    if (d && !d.open) d.showModal();
    return () => d?.close();
  }, []);
  return (
    <dialog ref={dialog} className="modal" aria-label={title}
      onCancel={(e) => { e.preventDefault(); onClose(); }}
      onClick={(e) => { if (e.target === dialog.current) onClose(); }}>
      <div className="modal-body">
        <header className="modal-head">
          <h2>{title}</h2>
          <button type="button" className="icon-btn modal-close" aria-label="Fermer" onClick={onClose}><Icon name="x" size={18} /></button>
        </header>
        {children}
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </dialog>
  );
}
