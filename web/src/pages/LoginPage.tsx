import { useState, type FormEvent } from "react";
import { Link, useLocation } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { ApiError } from "../api/errors";
import { useApplyAuth } from "../auth/useAuthActions";
import { AuthLayout } from "../components/Layout";
import { Alert, Button, ErrorAlert, TextField } from "../components/ui";

export function LoginPage() {
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const applyAuth = useApplyAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");

  // La redirection vers la page demandée est faite par GuestOnly dès que la session existe.
  const login = useMutation({
    mutationFn: () => call(api.POST("/api/auth/login", { body: { email, password } })),
    onSuccess: applyAuth,
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    login.mutate();
  };

  const tooMany = login.error instanceof ApiError && login.error.code === "too_many_login_attempts";

  return (
    <AuthLayout>
      <form className="card form" onSubmit={submit} noValidate>
        <h1>Connexion</h1>
        {notice && <Alert kind="success">{notice}</Alert>}
        {tooMany ? (
          <Alert kind="error">Trop de tentatives de connexion. Patientez quelques minutes avant de réessayer.</Alert>
        ) : (
          <ErrorAlert error={login.error} />
        )}
        <TextField
          label="E-mail personnel"
          type="email"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
          autoFocus
        />
        <TextField
          label="Mot de passe"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <Button type="submit" block loading={login.isPending} disabled={!email || !password}>
          Se connecter
        </Button>
      </form>
      <div className="auth-links">
        <Link to="/mot-de-passe-oublie">Mot de passe oublié ?</Link>
        <span>
          Pas encore de compte ? <Link to="/inscription">Créer un compte étudiant</Link>
        </span>
      </div>
    </AuthLayout>
  );
}
