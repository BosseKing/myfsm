import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { useApplyAuth } from "../auth/useAuthActions";
import { GroupPicker } from "../components/GroupPicker";
import { AuthLayout } from "../components/Layout";
import { Button, ErrorAlert, PasswordField, TextField } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";

export function RegisterPage() {
  const applyAuth = useApplyAuth();
  const [form, setForm] = useState({ firstName: "", lastName: "", email: "", password: "" });
  const [groupId, setGroupId] = useState<string | null>(null);
  const [tried, setTried] = useState(false);
  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value });

  // Pas de second champ « confirmation » : le bouton « Afficher » permet de vérifier ce qu'on a tapé.
  const register = useMutation({
    mutationFn: () =>
      call(api.POST("/api/auth/register", { body: { ...form, confirmPassword: form.password, groupId: groupId! } })),
    onSuccess: applyAuth,
  });

  const email = form.email.trim().toLowerCase();
  const errors = {
    firstName: !form.firstName.trim() ? "Indique ton prénom." : undefined,
    lastName: !form.lastName.trim() ? "Indique ton nom." : undefined,
    email: !email
      ? "Indique ton e-mail personnel."
      : email.endsWith(`@${UNIVERSITY_DOMAIN}`)
        ? `Utilise une adresse personnelle (Gmail, Outlook…), pas l'adresse @${UNIVERSITY_DOMAIN}.`
        : undefined,
    password: form.password.length < 8 ? "8 caractères minimum." : undefined,
    group: !groupId ? "Choisis ta classe." : undefined,
  };
  // L'adresse universitaire est signalée tout de suite, sans attendre l'envoi.
  const show = (key: keyof typeof errors) => (tried || (key === "email" && email.endsWith(`@${UNIVERSITY_DOMAIN}`)) ? errors[key] : undefined);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    setTried(true);
    if (Object.values(errors).every((x) => !x)) register.mutate();
  };

  return (
    <AuthLayout>
      <form className="card form" onSubmit={submit} noValidate>
        <div>
          <h1>Créer mon compte</h1>
          <p className="auth-lede">
            Réservé aux étudiants de la FSM : tu confirmeras ensuite ton adresse <span className="nowrap">@{UNIVERSITY_DOMAIN}</span>.
          </p>
        </div>
        <ErrorAlert error={register.error} />
        <div className="row">
          <TextField label="Prénom" autoComplete="given-name" value={form.firstName} onChange={set("firstName")} error={show("firstName")} required />
          <TextField label="Nom" autoComplete="family-name" value={form.lastName} onChange={set("lastName")} error={show("lastName")} required />
        </div>
        <TextField
          label="E-mail personnel"
          type="email"
          inputMode="email"
          autoComplete="email"
          value={form.email}
          onChange={set("email")}
          error={show("email")}
          required
          hint="Pour te connecter. L'adresse universitaire sert seulement à vérifier que tu es étudiant."
        />
        <PasswordField
          label="Mot de passe"
          autoComplete="new-password"
          value={form.password}
          onChange={set("password")}
          error={show("password")}
          required
          hint="8 caractères minimum."
        />

        <fieldset className="field auth-group">
          <legend>Ma classe</legend>
          <GroupPicker value={groupId} onChange={setGroupId} />
          {show("group") && <span className="hint field-error" role="alert">{errors.group}</span>}
        </fieldset>

        <Button type="submit" block loading={register.isPending}>
          Créer mon compte
        </Button>
        <p className="muted small">Tu pourras changer de classe librement pendant 24 h.</p>
      </form>
      <div className="auth-links">
        <span>
          Déjà inscrit ? <Link to="/connexion">Se connecter</Link>
        </span>
      </div>
    </AuthLayout>
  );
}
