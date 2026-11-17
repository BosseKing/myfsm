import { useState, type FormEvent } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { AuthLayout } from "../components/Layout";
import { Alert, Button, ErrorAlert, TextField } from "../components/ui";

/** Lien reçu par e-mail : /invitation?token=… (compte Enseignant / Admin créé par un admin). */
export function InvitationPage() {
  const [params] = useSearchParams();
  const token = params.get("token") ?? "";
  const navigate = useNavigate();
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");

  const accept = useMutation({
    mutationFn: () => call(api.POST("/api/invitations/accept", { body: { token, password, confirmPassword } })),
    onSuccess: () =>
      navigate("/connexion", { replace: true, state: { notice: "Compte activé. Connectez-vous avec votre e-mail et ce mot de passe." } }),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    accept.mutate();
  };
  const mismatch = confirmPassword.length > 0 && password !== confirmPassword;

  return (
    <AuthLayout subtitle="Activation du compte">
      {!token ? (
        <Alert kind="error">Lien d'invitation incomplet. Ouvrez le lien reçu par e-mail.</Alert>
      ) : (
        <form className="card form" onSubmit={submit} noValidate>
          <h1>Choisir mon mot de passe</h1>
          <ErrorAlert error={accept.error} />
          <TextField label="Mot de passe" type="password" autoComplete="new-password" value={password}
            onChange={(e) => setPassword(e.target.value)} required autoFocus hint="8 caractères minimum." />
          <TextField label="Confirmation" type="password" autoComplete="new-password" value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)} required
            hint={mismatch ? "Les mots de passe ne correspondent pas." : undefined} />
          <Button type="submit" block loading={accept.isPending} disabled={password.length < 8 || password !== confirmPassword}>
            Activer mon compte
          </Button>
        </form>
      )}
      <div className="auth-links"><Link to="/connexion">Aller à la connexion</Link></div>
    </AuthLayout>
  );
}
