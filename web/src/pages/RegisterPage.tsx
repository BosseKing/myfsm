import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { useApplyAuth } from "../auth/useAuthActions";
import { GroupPicker } from "../components/GroupPicker";
import { AuthLayout } from "../components/Layout";
import { Button, ErrorAlert, PasswordField, TextField } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";

/** Trois étapes courtes : chaque écran tient sans défiler, même sur un petit téléphone. */
const STEPS = ["Ton nom", "Ta connexion", "Ta classe"] as const;

export function RegisterPage() {
  const applyAuth = useApplyAuth();
  const [form, setForm] = useState({ firstName: "", lastName: "", email: "", password: "" });
  const [groupId, setGroupId] = useState<string | null>(null);
  const [step, setStep] = useState(0);
  const [tried, setTried] = useState([false, false, false]);
  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value });

  // Pas de second champ « confirmation » : le bouton « Afficher » permet de vérifier ce qu'on a tapé.
  const register = useMutation({
    mutationFn: () =>
      call(api.POST("/api/auth/register", { body: { ...form, confirmPassword: form.password, groupId: groupId! } })),
    onSuccess: applyAuth,
  });

  const email = form.email.trim().toLowerCase();
  const universityEmail = email.endsWith(`@${UNIVERSITY_DOMAIN}`);
  const errors = {
    firstName: !form.firstName.trim() ? "Indique ton prénom." : undefined,
    lastName: !form.lastName.trim() ? "Indique ton nom." : undefined,
    email: !email
      ? "Indique ton e-mail personnel."
      : universityEmail
        ? `Utilise une adresse personnelle (Gmail, Outlook…), pas l'adresse @${UNIVERSITY_DOMAIN}.`
        : undefined,
    password: form.password.length < 8 ? "8 caractères minimum." : undefined,
    group: !groupId ? "Choisis ta classe." : undefined,
  };
  const fieldsOf: (keyof typeof errors)[][] = [["firstName", "lastName"], ["email", "password"], ["group"]];
  // L'adresse universitaire est signalée tout de suite, sans attendre « Continuer ».
  const show = (key: keyof typeof errors, s: number) =>
    tried[s] || (key === "email" && universityEmail) ? errors[key] : undefined;

  // Bouton jamais grisé : « Continuer » sur une étape incomplète montre ce qui manque.
  const submit = (e: FormEvent) => {
    e.preventDefault();
    setTried((t) => t.map((v, i) => (i === step ? true : v)));
    if ((fieldsOf[step] ?? []).some((k) => errors[k])) return;
    if (step < STEPS.length - 1) setStep(step + 1);
    else register.mutate();
  };

  return (
    <AuthLayout>
      <form className="card form form-float" onSubmit={submit} noValidate>
        <div>
          <h1>Créer mon compte</h1>
          {step === 0 && (
            <p className="auth-lede">
              Réservé aux étudiants de la FSM : tu confirmeras ensuite ton adresse <span className="nowrap">@{UNIVERSITY_DOMAIN}</span>.
            </p>
          )}
          <div className="auth-steps" aria-live="polite">
            <span>Étape {step + 1} sur {STEPS.length} · {STEPS[step]}</span>
            <div className="auth-steps-bar" aria-hidden>
              {STEPS.map((s, i) => <i key={s} className={i <= step ? "done" : undefined} />)}
            </div>
          </div>
        </div>

        {step === 0 && (
          <>
            <TextField label="Prénom" autoComplete="given-name" value={form.firstName} onChange={set("firstName")} error={show("firstName", 0)} required autoFocus />
            <TextField label="Nom" autoComplete="family-name" value={form.lastName} onChange={set("lastName")} error={show("lastName", 0)} required />
          </>
        )}

        {step === 1 && (
          <>
            <TextField
              label="E-mail personnel"
              type="email"
              inputMode="email"
              autoComplete="email"
              value={form.email}
              onChange={set("email")}
              error={show("email", 1)}
              required
              autoFocus
              hint="Pour te connecter. L'adresse universitaire sert seulement à vérifier que tu es étudiant."
            />
            <PasswordField
              label="Mot de passe"
              autoComplete="new-password"
              value={form.password}
              onChange={set("password")}
              error={show("password", 1)}
              required
              hint="8 caractères minimum."
            />
          </>
        )}

        {step === 2 && (
          <div className="auth-group">
            <GroupPicker value={groupId} onChange={setGroupId} />
            {show("group", 2) && <span className="hint field-error" role="alert">{errors.group}</span>}
            <p className="muted small">Tu pourras changer de classe librement pendant 24 h.</p>
          </div>
        )}

        {step === STEPS.length - 1 && <ErrorAlert error={register.error} />}

        <div className="auth-actions">
          {step > 0 && (
            <Button type="button" variant="secondary" onClick={() => setStep(step - 1)}>Retour</Button>
          )}
          <Button type="submit" loading={register.isPending}>
            {step < STEPS.length - 1 ? "Continuer" : "Créer mon compte"}
          </Button>
        </div>
      </form>
      <div className="auth-links">
        <span>
          Déjà inscrit ? <Link to="/connexion">Se connecter</Link>
        </span>
      </div>
    </AuthLayout>
  );
}
