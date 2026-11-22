import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { api, call, type Schemas } from "../api/client";
import { ApiError } from "../api/errors";
import { isStudent, useCurrentUser } from "../auth/session";
import { useApplyAuth } from "../auth/useAuthActions";
import { Alert, Button, ErrorAlert, PageHeader, TextField } from "../components/ui";
import { formatDateTime, UNIVERSITY_DOMAIN } from "../format";

function useSecondsUntil(iso: string | null) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!iso) return;
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [iso]);
  return iso ? Math.max(0, Math.ceil((new Date(iso).getTime() - now) / 1000)) : 0;
}

export function VerificationPage() {
  const user = useCurrentUser();
  const applyAuth = useApplyAuth();
  const navigate = useNavigate();
  const [localPart, setLocalPart] = useState("");
  const [code, setCode] = useState("");
  const [sent, setSent] = useState<Schemas["VerificationCodeSentResponse"] | null>(null);
  const [resendAt, setResendAt] = useState<string | null>(null);
  const wait = useSecondsUntil(resendAt);
  const verifiedHere = useRef(false);

  const universityEmail = `${localPart.trim().toLowerCase()}@${UNIVERSITY_DOMAIN}`;

  const send = useMutation({
    mutationFn: () => call(api.POST("/api/verification/university-email", { body: { universityEmail } })),
    onSuccess: (result) => {
      setSent(result);
      setResendAt(result.resendAvailableAt);
      setCode("");
    },
    onError: (error) => {
      if (error instanceof ApiError && error.code === "code_resend_too_soon") {
        const retryAfter = Number(error.extensions.retryAfterSeconds ?? 60);
        setResendAt(new Date(Date.now() + retryAfter * 1000).toISOString());
      }
    },
  });

  const confirmCode = useMutation({
    mutationFn: () => call(api.POST("/api/verification/university-email/confirm", { body: { code } })),
    onSuccess: (auth) => {
      verifiedHere.current = true;
      applyAuth(auth);
      navigate("/", { replace: true, state: { notice: "Compte vérifié : bienvenue sur myFsm !" } });
    },
  });

  // Après une confirmation réussie, c'est onSuccess qui redirige (avec le message de bienvenue).
  if ((!isStudent(user) || user.isVerified) && !verifiedHere.current) return <Navigate to="/" replace />;

  const submitEmail = (e: FormEvent) => {
    e.preventDefault();
    send.mutate();
  };
  const submitCode = (e: FormEvent) => {
    e.preventDefault();
    confirmCode.mutate();
  };

  return (
    <main className="page page-narrow">
      <PageHeader title="Vérifier mon compte">
        Un code à 6 chiffres sera envoyé sur votre adresse universitaire.
      </PageHeader>

      <div className="stack">
        <form className="card form" onSubmit={submitEmail} noValidate>
          <ErrorAlert error={send.error} />
          <div className="field">
            <label htmlFor="uni-local">Adresse universitaire</label>
            <div style={{ display: "flex", alignItems: "center", gap: ".4rem" }}>
              <input id="uni-local" value={localPart} autoComplete="off" autoCapitalize="none" inputMode="email"
                onChange={(e) => setLocalPart(e.target.value.split("@")[0] ?? "")} placeholder="prenom.nom" required
                disabled={!!sent} />
              <span className="muted" style={{ whiteSpace: "nowrap" }}>@{UNIVERSITY_DOMAIN}</span>
            </div>
          </div>
          {!sent ? (
            <Button type="submit" block loading={send.isPending} disabled={!localPart.trim() || wait > 0}>
              {wait > 0 ? `Patientez ${wait} s` : "Envoyer le code"}
            </Button>
          ) : (
            <div className="actions">
              <Button type="submit" variant="secondary" loading={send.isPending} disabled={wait > 0}>
                {wait > 0 ? `Renvoyer dans ${wait} s` : "Renvoyer le code"}
              </Button>
              <Button type="button" variant="secondary" onClick={() => { setSent(null); confirmCode.reset(); }}>
                Changer d'adresse
              </Button>
            </div>
          )}
        </form>

        {sent && (
          <form className="card form" onSubmit={submitCode} noValidate>
            <Alert kind="info">
              Code envoyé à <strong>{universityEmail}</strong>. Il expire le {formatDateTime(sent.expiresAt)}.
            </Alert>
            <ErrorAlert error={confirmCode.error} />
            {confirmCode.error instanceof ApiError && confirmCode.error.code === "invalid_code" && (
              <p className="small muted">Essais restants : {String(confirmCode.error.extensions.remainingAttempts ?? "?")}</p>
            )}
            <TextField label="Code reçu" className="code-input" inputMode="numeric" autoComplete="one-time-code"
              maxLength={6} value={code} onChange={(e) => setCode(e.target.value.replace(/\D/g, ""))} required autoFocus />
            <Button type="submit" block loading={confirmCode.isPending} disabled={code.length !== 6}>Valider</Button>
          </form>
        )}

        <p className="small muted">
          Pas d'accès à votre messagerie universitaire ? Votre délégué de classe peut valider votre compte.{" "}
          <Link to="/parametres">Retour aux paramètres</Link>
        </p>
      </div>
    </main>
  );
}
