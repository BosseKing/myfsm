import { useState, type FormEvent } from "react";
import { Link, useLocation } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call } from "../api/client";
import { ApiError } from "../api/errors";
import { useApplyAuth } from "../auth/useAuthActions";
import { AuthLayout } from "../components/Layout";
import { Alert, Button, ErrorAlert, PasswordField, TextField } from "../components/ui";

export function LoginPage() {
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const applyAuth = useApplyAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [tried, setTried] = useState(false);

  // La redirection vers la page demandée est faite par GuestOnly dès que la session existe.
  const login = useMutation({
    mutationFn: () => call(api.POST("/api/auth/login", { body: { email, password } })),
    onSuccess: applyAuth,
  });

  const errors = {
    email: !email.trim() ? "Indiquez votre e-mail." : undefined,
    password: !password ? "Indiquez votre mot de passe." : undefined,
  };

  // Bouton jamais grisé : un clic sur un formulaire incomplet montre ce qui manque.
  const submit = (e: FormEvent) => {
    e.preventDefault();
    setTried(true);
    if (!errors.email && !errors.password) login.mutate();
  };

  const tooMany = login.error instanceof ApiError && login.error.code === "too_many_login_attempts";

  return (
    <AuthLayout>
      <form className="card form form-float" onSubmit={submit} noValidate>
        <div>
          <h1>Connexion</h1>
          <p className="auth-lede">Avec votre e-mail personnel.</p>
        </div>
        {notice && <Alert kind="success">{notice}</Alert>}
        {tooMany ? (
          <Alert kind="error">Trop de tentatives de connexion. Patientez quelques minutes avant de réessayer.</Alert>
        ) : (
          <ErrorAlert error={login.error} />
        )}
        <TextField
          label="E-mail"
          type="email"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          error={tried ? errors.email : undefined}
          required
          autoFocus
        />
        <PasswordField
          label="Mot de passe"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          error={tried ? errors.password : undefined}
          required
        />
        <Link className="auth-forgot" to="/mot-de-passe-oublie">Mot de passe oublié ?</Link>
        <Button type="submit" block loading={login.isPending}>
          Se connecter
        </Button>
      </form>
      <div className="auth-links">
        <span>
          Pas encore de compte ? <Link to="/inscription">Créer un compte</Link>
        </span>
      </div>
    </AuthLayout>
  );
}
