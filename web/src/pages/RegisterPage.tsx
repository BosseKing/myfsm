import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { useApplyAuth } from "../auth/useAuthActions";
import { GroupPicker } from "../components/GroupPicker";
import { AuthLayout } from "../components/Layout";
import { Alert, Button, ErrorAlert, TextField } from "../components/ui";
import { UNIVERSITY_DOMAIN } from "../format";

export function RegisterPage() {
  const applyAuth = useApplyAuth();
  const [form, setForm] = useState({ firstName: "", lastName: "", email: "", password: "", confirmPassword: "" });
  const [groupId, setGroupId] = useState<string | null>(null);
  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value });

  const register = useMutation({
    mutationFn: () => call(api.POST("/api/auth/register", { body: { ...form, groupId: groupId! } })),
    onSuccess: applyAuth,
  });

  const isUniversityEmail = form.email.trim().toLowerCase().endsWith(`@${UNIVERSITY_DOMAIN}`);
  const mismatch = form.confirmPassword.length > 0 && form.password !== form.confirmPassword;
  const canSubmit =
    form.firstName && form.lastName && form.email && form.password.length >= 8 && !mismatch && !isUniversityEmail && groupId;

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (canSubmit) register.mutate();
  };

  return (
    <AuthLayout subtitle="Inscription étudiant">
      <form className="card form" onSubmit={submit} noValidate>
        <h1>Créer mon compte</h1>
        <ErrorAlert error={register.error} />
        <div className="row">
          <TextField label="Prénom" autoComplete="given-name" value={form.firstName} onChange={set("firstName")} required />
          <TextField label="Nom" autoComplete="family-name" value={form.lastName} onChange={set("lastName")} required />
        </div>
        <TextField
          label="E-mail personnel"
          type="email"
          inputMode="email"
          autoComplete="email"
          value={form.email}
          onChange={set("email")}
          required
          hint="Votre adresse de connexion. L'adresse universitaire servira uniquement à vérifier votre statut."
        />
        {isUniversityEmail && (
          <Alert kind="warning">Utilisez une adresse personnelle (Gmail, Outlook…), pas l'adresse @{UNIVERSITY_DOMAIN}.</Alert>
        )}
        <div className="row">
          <TextField
            label="Mot de passe"
            type="password"
            autoComplete="new-password"
            value={form.password}
            onChange={set("password")}
            required
            hint="8 caractères minimum."
          />
          <TextField
            label="Confirmation"
            type="password"
            autoComplete="new-password"
            value={form.confirmPassword}
            onChange={set("confirmPassword")}
            required
            hint={mismatch ? "Les mots de passe ne correspondent pas." : undefined}
          />
        </div>

        <fieldset className="form" style={{ border: 0, padding: 0, margin: 0 }}>
          <legend style={{ fontWeight: 700, marginBottom: ".5rem" }}>Ma classe</legend>
          <GroupPicker value={groupId} onChange={setGroupId} />
        </fieldset>

        <Button type="submit" block loading={register.isPending} disabled={!canSubmit}>
          Créer mon compte
        </Button>
        <p className="muted small">
          Votre compte sera limité tant que vous n'aurez pas confirmé votre adresse @{UNIVERSITY_DOMAIN}. Vous pourrez
          changer de classe librement pendant 24 h.
        </p>
      </form>
      <div className="auth-links">
        <span>
          Déjà inscrit ? <Link to="/connexion">Se connecter</Link>
        </span>
      </div>
    </AuthLayout>
  );
}
