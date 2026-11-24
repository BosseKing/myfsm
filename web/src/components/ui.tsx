import { useId, useState, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes } from "react";
import { errorMessages } from "../api/errors";
import { Icon } from "./Icon";

export function Spinner({ label }: { label?: string }) {
  return <span className="spinner" role="status" aria-label={label ?? "Chargement"} />;
}

export function Loading({ label = "Chargement…" }: { label?: string }) {
  return (
    <div className="center">
      <Spinner label={label} /> {label}
    </div>
  );
}

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: "primary" | "secondary" | "danger";
  size?: "normal" | "small";
  block?: boolean;
  loading?: boolean;
};

export function Button({ variant = "primary", size = "normal", block, loading, disabled, className, children, ...rest }: ButtonProps) {
  const classes = ["btn", variant !== "primary" && `btn-${variant}`, size === "small" && "btn-small", block && "btn-block", className]
    .filter(Boolean)
    .join(" ");
  return (
    <button className={classes} disabled={disabled || loading} aria-busy={loading || undefined} {...rest}>
      {loading && <span className="spinner" aria-hidden />}
      {children}
    </button>
  );
}

export function Alert({ kind, children }: { kind: "error" | "success" | "warning" | "info"; children: ReactNode }) {
  return (
    <div className={`alert alert-${kind}`} role={kind === "error" ? "alert" : "status"}>
      {children}
    </div>
  );
}

export function ErrorAlert({ error }: { error: unknown }) {
  if (!error) return null;
  const messages = errorMessages(error);
  return (
    <Alert kind="error">
      {messages.length === 1 ? messages[0] : (
        <ul>
          {messages.map((m) => <li key={m}>{m}</li>)}
        </ul>
      )}
    </Alert>
  );
}

type FieldProps = InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: ReactNode; error?: string };

/** Champ texte. `error` : message affiché sous le champ (et lu par les lecteurs d'écran), à la place de l'aide. */
export function TextField({ label, hint, error, id, ...input }: FieldProps) {
  const generated = useId();
  const inputId = id ?? generated;
  return (
    <div className="field">
      <label htmlFor={inputId}>{label}</label>
      <input id={inputId} placeholder=" " aria-invalid={error ? true : undefined} aria-describedby={error || hint ? `${inputId}-note` : undefined} {...input} />
      <FieldNote id={`${inputId}-note`} hint={hint} error={error} />
    </div>
  );
}

/** Mot de passe avec bouton « Afficher » : on vérifie ce qu'on a tapé (pas besoin de le saisir deux fois). */
export function PasswordField({ label, hint, error, id, ...input }: Omit<FieldProps, "type">) {
  const generated = useId();
  const inputId = id ?? generated;
  const [visible, setVisible] = useState(false);
  return (
    <div className="field">
      <label htmlFor={inputId}>{label}</label>
      <div className="password-input">
        <input id={inputId} type={visible ? "text" : "password"} autoCapitalize="off" spellCheck={false} placeholder=" "
          aria-invalid={error ? true : undefined} aria-describedby={error || hint ? `${inputId}-note` : undefined} {...input} />
        <button type="button" className="password-toggle" onClick={() => setVisible((v) => !v)}
          aria-label={visible ? "Masquer le mot de passe" : "Afficher le mot de passe"} aria-pressed={visible}>
          <Icon name={visible ? "eyeOff" : "eye"} size={20} />
        </button>
      </div>
      <FieldNote id={`${inputId}-note`} hint={hint} error={error} />
    </div>
  );
}

function FieldNote({ id, hint, error }: { id: string; hint?: ReactNode; error?: string }) {
  if (error) return <span id={id} className="hint field-error" role="alert">{error}</span>;
  return hint ? <span id={id} className="hint">{hint}</span> : null;
}

type SelectFieldProps = SelectHTMLAttributes<HTMLSelectElement> & { label: string; hint?: ReactNode; children: ReactNode };

export function SelectField({ label, hint, id, children, ...select }: SelectFieldProps) {
  const generated = useId();
  const selectId = id ?? generated;
  return (
    <div className="field">
      <label htmlFor={selectId}>{label}</label>
      <select id={selectId} {...select}>
        {children}
      </select>
      {hint && <span className="hint">{hint}</span>}
    </div>
  );
}

export function PageHeader({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <header className="page-header">
      <h1>{title}</h1>
      {children && <p>{children}</p>}
    </header>
  );
}
