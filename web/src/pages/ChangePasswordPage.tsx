import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { useCurrentUser } from "../auth/session";
import { useApplyAuth } from "../auth/useAuthActions";
import { Alert, Button, ErrorAlert, PageHeader, TextField } from "../components/ui";

export function ChangePasswordPage() {
  const user = useCurrentUser();
  const applyAuth = useApplyAuth();
  const navigate = useNavigate();
  const [currentPassword, setCurrent] = useState("");
  const [newPassword, setNew] = useState("");
  const [confirmPassword, setConfirm] = useState("");
  const forced = user.mustChangePassword;

  const change = useMutation({
    mutationFn: () => call(api.POST("/api/auth/password/change", { body: { currentPassword, newPassword, confirmPassword } })),
    onSuccess: (auth) => {
      applyAuth(auth);
      navigate("/parametres", { replace: true, state: { notice: "Mot de passe modifié. Vos autres appareils ont été déconnectés." } });
    },
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    change.mutate();
  };
  const mismatch = confirmPassword.length > 0 && newPassword !== confirmPassword;

  return (
    <main className="page page-narrow">
      <PageHeader title="Changer de mot de passe" />
      <form className="card form" onSubmit={submit} noValidate>
        {forced && (
          <Alert kind="warning">
            Pour sécuriser votre compte, choisissez un nouveau mot de passe avant de continuer.
          </Alert>
        )}
        <ErrorAlert error={change.error} />
        <TextField label="Mot de passe actuel" type="password" autoComplete="current-password" value={currentPassword}
          onChange={(e) => setCurrent(e.target.value)} required autoFocus />
        <TextField label="Nouveau mot de passe" type="password" autoComplete="new-password" value={newPassword}
          onChange={(e) => setNew(e.target.value)} required hint="8 caractères minimum, différent de l'actuel." />
        <TextField label="Confirmation" type="password" autoComplete="new-password" value={confirmPassword}
          onChange={(e) => setConfirm(e.target.value)} required
          hint={mismatch ? "Les mots de passe ne correspondent pas." : undefined} />
        <div className="actions">
          <Button type="submit" loading={change.isPending}
            disabled={!currentPassword || newPassword.length < 8 || newPassword !== confirmPassword}>
            Enregistrer
          </Button>
          {!forced && <Link className="btn btn-secondary" to="/parametres">Annuler</Link>}
        </div>
      </form>
    </main>
  );
}
