import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useLocation } from "react-router";
import { api, call } from "../api/client";
import { communityPath, roleLabel } from "../communities/communities";
import { CommunityAvatar } from "../communities/components";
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
      <PageHeader title="Mon profil" />
      <div className="stack">
        {notice && <Alert kind="success">{notice}</Alert>}

        {student && !user.isVerified && (
          <Alert kind="warning">
            <strong>Compte non vérifié.</strong> Confirmez votre adresse @{UNIVERSITY_DOMAIN} pour accéder à tout myFsm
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

        {user.role === "Delegue" && user.isVerified && (
          <Link to="/delegue" className="card profile-link">
            <span><strong>Ma classe</strong><span className="muted small"> · valider les comptes de ta classe</span></span>
          </Link>
        )}

        {(!student || user.isVerified) && <MyClubs />}
        {(!student || user.isVerified) && <SearchVisibility hidden={user.hideFromSearch ?? false} />}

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

/** Participations confirmées à des clubs (seuls les membres confirmés par le club apparaissent). */
function MyClubs() {
  const clubs = useQuery({ queryKey: ["communities", "my-clubs"], queryFn: () => call(api.GET("/api/me/clubs")) });
  return (
    <section className="card">
      <div className="card-title">
        <h2>Clubs</h2>
        <Link to="/clubs" className="small">Voir les clubs</Link>
      </div>
      {clubs.isPending ? null : clubs.isError ? <ErrorAlert error={clubs.error} /> : clubs.data.length === 0 ? (
        <p className="muted small">Aucune participation confirmée. Sur la page d'un club, clique sur « Je suis membre » : le club confirmera.</p>
      ) : (
        <ul className="profile-clubs">
          {clubs.data.map((c) => (
            <li key={c.clubId}>
              <Link to={communityPath({ kind: "Club", slug: c.slug })}>
                <CommunityAvatar name={c.name} url={c.imageUrl} size={36} />
                <span><strong>{c.name}</strong><span className="muted small">{[roleLabel(c.role, "Club"), c.position].filter(Boolean).join(" · ") || "Membre"}</span></span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

/** « Ne pas apparaître dans les recherches » (invitations dans les groupes). */
function SearchVisibility({ hidden }: { hidden: boolean }) {
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: (value: boolean) => call(api.PUT("/api/me/search-visibility", { body: { hidden: value } })),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ["me"] }),
  });
  const value = save.isPending ? !!save.variables : hidden;
  return (
    <section className="card">
      <h2>Confidentialité</h2>
      <label className="check">
        <input type="checkbox" checked={value} onChange={(e) => save.mutate(e.target.checked)} />
        <span><strong>Ne pas apparaître dans les recherches</strong> : on ne pourra plus te trouver par ton nom pour t'inviter dans un groupe. Ton adresse e-mail n'est jamais montrée.</span>
      </label>
      <ErrorAlert error={save.error} />
    </section>
  );
}
