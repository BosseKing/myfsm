import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { AuthLayout } from "../components/Layout";
import { Alert, Button, ErrorAlert, TextField } from "../components/ui";

export function ForgotPasswordPage() {
  const navigate = useNavigate();
  const [step, setStep] = useState<"email" | "code">("email");
  const [email, setEmail] = useState("");
  const [code, setCode] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");

  const request = useMutation({
    mutationFn: () => call(api.POST("/api/auth/password/forgot", { body: { email } })),
    onSuccess: () => setStep("code"),
  });

  const reset = useMutation({
    mutationFn: () =>
      call(api.POST("/api/auth/password/reset", { body: { email, code, newPassword: password, confirmPassword } })),
    onSuccess: () =>
      navigate("/connexion", { replace: true, state: { notice: "Mot de passe modifié. Connectez-vous avec le nouveau." } }),
  });

  const mismatch = confirmPassword.length > 0 && password !== confirmPassword;

  if (step === "email") {
    const submit = (e: FormEvent) => {
      e.preventDefault();
      request.mutate();
    };
    return (
      <AuthLayout>
        <form className="card form form-float" onSubmit={submit} noValidate>
          <h1>Mot de passe oublié</h1>
          <p className="muted">
            Saisissez votre e-mail personnel, ou votre adresse universitaire si vous l'avez vérifiée. Vous recevrez un code
            valable 1 heure.
          </p>
          <ErrorAlert error={request.error} />
          <TextField label="E-mail" type="email" inputMode="email" autoComplete="email" value={email}
            onChange={(e) => setEmail(e.target.value)} required autoFocus />
          <Button type="submit" block loading={request.isPending} disabled={!email}>Recevoir un code</Button>
        </form>
        <div className="auth-links"><Link to="/connexion">Retour à la connexion</Link></div>
      </AuthLayout>
    );
  }

  const submit = (e: FormEvent) => {
    e.preventDefault();
    reset.mutate();
  };
  return (
    <AuthLayout>
      <form className="card form form-float" onSubmit={submit} noValidate>
        <h1>Nouveau mot de passe</h1>
        <Alert kind="info">
          Si un compte correspond à <strong>{email}</strong>, un code à 6 chiffres vient d'y être envoyé.
        </Alert>
        <ErrorAlert error={reset.error} />
        <TextField label="Code reçu" className="code-input" inputMode="numeric" autoComplete="one-time-code" maxLength={6}
          value={code} onChange={(e) => setCode(e.target.value.replace(/\D/g, ""))} required autoFocus />
        <TextField label="Nouveau mot de passe" type="password" autoComplete="new-password" value={password}
          onChange={(e) => setPassword(e.target.value)} required hint="8 caractères minimum." />
        <TextField label="Confirmation" type="password" autoComplete="new-password" value={confirmPassword}
          onChange={(e) => setConfirmPassword(e.target.value)} required
          hint={mismatch ? "Les mots de passe ne correspondent pas." : undefined} />
        <Button type="submit" block loading={reset.isPending}
          disabled={code.length !== 6 || password.length < 8 || password !== confirmPassword}>
          Changer le mot de passe
        </Button>
        <p className="small muted">Toutes vos sessions ouvertes seront fermées.</p>
      </form>
      <div className="auth-links">
        <button type="button" className="btn-link" onClick={() => { reset.reset(); setStep("email"); }}>
          Pas reçu de code ? Recommencer
        </button>
      </div>
    </AuthLayout>
  );
}
