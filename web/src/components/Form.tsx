import "./form.css";
import type { ReactNode } from "react";
import { BackLink } from "./Social";

/**
 * Page de formulaire : en-tête (retour, titre), sections numérotées à gauche, aperçu en direct à droite sur
 * ordinateur (masqué sur mobile), barre d'envoi fixe en bas de l'écran.
 */
export function FormPage({ back, title, intro, preview, children }: {
  back: { to: string; label: string }; title: string; intro?: ReactNode; preview?: ReactNode; children: ReactNode;
}) {
  return (
    <main className={`page page-form${preview ? " has-preview" : ""}`}>
      <BackLink to={back.to}>{back.label}</BackLink>
      <header className="form-head">
        <h1>{title}</h1>
        {intro && <p className="muted">{intro}</p>}
      </header>
      <div className="form-layout">
        <div className="form-main">{children}</div>
        {preview && (
          <aside className="form-preview" aria-label="Aperçu">
            <p className="form-preview-label">Aperçu</p>
            <div className="form-preview-frame" inert>{preview}</div>
          </aside>
        )}
      </div>
    </main>
  );
}

/** Section numérotée d'un formulaire. */
export function FormSection({ step, title, hint, children }: { step?: number; title: string; hint?: ReactNode; children: ReactNode }) {
  return (
    <section className="form-section">
      <header className="form-section-head">
        {step !== undefined && <span className="form-step" aria-hidden>{step}</span>}
        <div>
          <h2>{title}</h2>
          {hint && <p className="muted small">{hint}</p>}
        </div>
      </header>
      <div className="form-section-body">{children}</div>
    </section>
  );
}

/** Interrupteur (option oui / non) avec libellé et description. */
export function Switch({ checked, onChange, label, description, children }: {
  checked: boolean; onChange: (v: boolean) => void; label: string; description?: ReactNode; children?: ReactNode;
}) {
  return (
    <div className="switch-row">
      <label className="switch-label">
        <span className="switch-text"><strong>{label}</strong>{description && <span className="muted small">{description}</span>}</span>
        <input type="checkbox" role="switch" className="switch" checked={checked} onChange={(e) => onChange(e.target.checked)} />
      </label>
      {checked && children && <div className="switch-extra">{children}</div>}
    </div>
  );
}

/** Carte à cocher (choix multiples ou uniques présentés en cartes). */
export function ChoiceCard({ type = "checkbox", name, checked, onChange, title, description }: {
  type?: "checkbox" | "radio"; name?: string; checked: boolean; onChange: (v: boolean) => void; title: ReactNode; description?: ReactNode;
}) {
  return (
    <label className="choice choice-card">
      <input type={type} name={name} checked={checked} onChange={(e) => onChange(e.target.checked)} />
      <span className="choice-text"><strong>{title}</strong>{description && <span className="muted small">{description}</span>}</span>
    </label>
  );
}

/**
 * Barre d'envoi fixe en bas de l'écran : bouton principal, annulation, et la raison quand le bouton est grisé
 * (« Choisis au moins une cible »).
 */
export function SubmitBar({ reason, children }: { reason?: string | null; children: ReactNode }) {
  return (
    <div className="submit-bar">
      <p className={`submit-reason${reason ? "" : " is-ready"}`} aria-live="polite">{reason ?? "Tout est prêt."}</p>
      <div className="submit-actions">{children}</div>
    </div>
  );
}
