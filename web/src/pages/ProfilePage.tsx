import { Link, useLocation } from "react-router";
import { isStudent } from "../auth/session";
import { useLogoutAll } from "../auth/useAuthActions";
import { useMe } from "../auth/useMe";
import { Alert, Button, ErrorAlert, PageHeader } from "../components/ui";
import { formatDate, roleLabels, UNIVERSITY_DOMAIN, verificationLabels } from "../format";

export function ProfilePage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const logoutAll = useLogoutAll();
  const student = isStudent(user);

  return (
    <main className="page">
      <PageHeader title={`Bonjour ${user.firstName}`} />
      <div className="stack">
        {notice && <Alert kind="success">{notice}</Alert>}

        {student && !user.isVerified && (
          <Alert kind="warning">
            <strong>Compte non vérifié.</strong> Confirmez votre adresse @{UNIVERSITY_DOMAIN} pour accéder à tout FSM Hub
            (ou demandez à votre délégué de valider votre compte).
            <div className="actions">
              <Link className="btn btn-small" to="/verification">Vérifier mon compte</Link>
            </div>
          </Alert>
        )}

        <div className="grid-2">
          <section className="card">
            <div className="card-title">
              <h2>Mon compte</h2>
              <span className="badge badge-primary">{roleLabels[user.role]}</span>
            </div>
            <dl className="kv">
              <dt>Nom</dt>
              <dd>{user.firstName} {user.lastName}</dd>
              <dt>E-mail</dt>
              <dd>{user.email}</dd>
              {student && (
                <>
                  <dt>Statut</dt>
                  <dd>
                    {user.isVerified ? (
                      <span className="badge badge-success">
                        Vérifié{user.verificationMethod ? ` (${verificationLabels[user.verificationMethod]})` : ""}
                      </span>
                    ) : (
                      <span className="badge badge-warning">Non vérifié</span>
                    )}
                  </dd>
                </>
              )}
              {user.universityEmail && (
                <>
                  <dt>Adresse universitaire</dt>
                  <dd>{user.universityEmail}</dd>
                </>
              )}
            </dl>
          </section>

          {student && (
            <section className="card">
              <div className="card-title">
                <h2>Ma classe</h2>
              </div>
              <p>
                <strong>{user.group?.fullName ?? "Aucune classe"}</strong>
              </p>
              {user.canChangeGroup ? (
                <Link className="btn btn-secondary" to="/classe">Changer de classe</Link>
              ) : (
                <p className="muted small">
                  Prochain changement possible le {formatDate(user.nextGroupChangeAllowedAt)} (un changement par mois).
                </p>
              )}
              {user.role === "Delegue" && (
                <p className="muted small" style={{ marginTop: ".75rem" }}>
                  Vous êtes délégué de cette classe : en changer vous fera repasser étudiant.
                </p>
              )}
            </section>
          )}
        </div>

        <section className="card">
          <h2>Sécurité</h2>
          <ErrorAlert error={logoutAll.error} />
          <div className="actions" style={{ marginTop: ".5rem" }}>
            <Link className="btn btn-secondary" to="/mot-de-passe">Changer de mot de passe</Link>
            <Button variant="secondary" loading={logoutAll.isPending}
              onClick={() => { if (confirm("Déconnecter tous vos appareils, y compris celui-ci ?")) logoutAll.mutate(); }}>
              Déconnecter tous mes appareils
            </Button>
          </div>
        </section>
      </div>
    </main>
  );
}
