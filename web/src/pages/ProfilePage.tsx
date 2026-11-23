import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useLocation } from "react-router";
import { api, call } from "../api/client";
import { communityPath, roleLabel } from "../communities/communities";
import { CommunityAvatar } from "../communities/components";
import { isStudent } from "../auth/session";
import { useLogout, useLogoutAll } from "../auth/useAuthActions";
import { useMe } from "../auth/useMe";
import { Icon } from "../components/Icon";
import { PersonAvatar } from "../components/Social";
import { ThemeSwitch } from "../components/ThemeSwitch";
import { Alert, ErrorAlert } from "../components/ui";
import { formatDate, roleLabels, UNIVERSITY_DOMAIN, verificationLabels } from "../format";
import { confirmAction } from "../components/Feedback";
import { BlockedAccounts, NetworkPrivacy } from "../network/SettingsSections";
import { NotificationSettingsSection } from "../notifications/NotificationsUI";

/**
 * Profil façon réseau social : en-tête (bannière neutre, initiales, nom, classe, statut), puis des cartes de
 * sections en listes de réglages (une ligne par information ou action).
 */
export function ProfilePage() {
  const user = useMe();
  const location = useLocation();
  const notice = (location.state as { notice?: string } | null)?.notice;
  const logout = useLogout();
  const logoutAll = useLogoutAll();
  const student = isStudent(user);
  const name = `${user.firstName} ${user.lastName}`;

  return (
    <main className="page page-profile page-settings">
      <header className="settings-head">
        <PersonAvatar name={name} size={56} />
        <div>
          <h1>Paramètres</h1>
          <p className="muted small">{[name, roleLabels[user.role], user.group?.fullName].filter(Boolean).join(" · ")}
            {student && (user.isVerified
              ? <> · <span className="badge badge-success">Compte vérifié</span></>
              : <> · <span className="badge badge-warning">Compte non vérifié</span></>)}
          </p>
        </div>
      </header>

      <div className="stack">
        {notice && <Alert kind="success">{notice}</Alert>}
        {student && !user.isVerified && (
          <Alert kind="warning">
            <strong>Compte non vérifié.</strong> Confirme ton adresse @{UNIVERSITY_DOMAIN} pour accéder à tout myFsm
            (ou demande à ton délégué de valider ton compte).
            <div className="actions">
              <Link className="btn btn-small" to="/verification">Vérifier mon compte</Link>
            </div>
          </Alert>
        )}

        <section className="card settings-card">
          <h2>Compte</h2>
          <ul className="settings-list">
            <li><span className="settings-label">E-mail</span><span className="settings-value">{user.email}</span></li>
            {user.universityEmail && <li><span className="settings-label">Adresse universitaire</span><span className="settings-value">{user.universityEmail}</span></li>}
            {student && user.isVerified && user.verificationMethod && (
              <li><span className="settings-label">Vérification</span><span className="settings-value">{verificationLabels[user.verificationMethod]}</span></li>
            )}
          </ul>
        </section>

        {student && (
          <section className="card settings-card">
            <h2>Classe</h2>
            <ul className="settings-list">
              <li>
                <span className="settings-label">Ma classe</span>
                <span className="settings-value"><strong>{user.group?.fullName ?? "Aucune classe"}</strong></span>
              </li>
              {user.canChangeGroup ? (
                <li><Link to="/classe" className="settings-link">Changer de classe <Icon name="chevronRight" size={18} /></Link></li>
              ) : (
                <li><span className="muted small">Prochain changement possible le {formatDate(user.nextGroupChangeAllowedAt)} (un changement par mois).</span></li>
              )}
              {user.role === "Delegue" && user.isVerified && (
                <li><Link to="/delegue" className="settings-link">Valider les comptes de ma classe <Icon name="chevronRight" size={18} /></Link></li>
              )}
            </ul>
            {user.role === "Delegue" && <p className="muted small">Tu es délégué de cette classe : en changer te fera repasser étudiant.</p>}
          </section>
        )}

        {!user.mustChangePassword && !user.mustReselectGroup && <NotificationSettingsSection />}
        {(!student || user.isVerified) && <MyClubs />}
        {(!student || user.isVerified) && <SearchVisibility hidden={user.hideFromSearch ?? false} />}
        {(!student || user.isVerified) && <BlockedAccounts />}

        <section className="card settings-card">
          <h2>Apparence</h2>
          <p className="muted small settings-help">Mémorisée sur cet appareil. « Système » suit le réglage de ton téléphone ou de ton ordinateur.</p>
          <ThemeSwitch />
        </section>

        <section className="card settings-card">
          <h2>Sécurité</h2>
          <ul className="settings-list">
            <li><Link to="/mot-de-passe" className="settings-link"><span><Icon name="key" size={18} /> Changer de mot de passe</span><Icon name="chevronRight" size={18} /></Link></li>
            <li>
              <button type="button" className="settings-link" disabled={logoutAll.isPending}
                onClick={() => { void confirmAction({ title: "Déconnecter tous tes appareils, y compris celui-ci ?", danger: true }).then((ok) => { if (ok) logoutAll.mutate(); }); }}>
                <span><Icon name="shield" size={18} /> Déconnecter tous mes appareils</span><Icon name="chevronRight" size={18} />
              </button>
            </li>
            <li>
              <button type="button" className="settings-link settings-danger" disabled={logout.isPending} onClick={() => logout.mutate()}>
                <span><Icon name="logout" size={18} /> Se déconnecter</span>
              </button>
            </li>
          </ul>
          <ErrorAlert error={logoutAll.error ?? logout.error} />
        </section>
      </div>
    </main>
  );
}

/** Participations confirmées à des clubs (seuls les membres confirmés par le club apparaissent). */
function MyClubs() {
  const clubs = useQuery({ queryKey: ["communities", "my-clubs"], queryFn: () => call(api.GET("/api/me/clubs")) });
  return (
    <section className="card settings-card">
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
    <section className="card settings-card">
      <h2>Confidentialité</h2>
      <label className="check settings-toggle">
        <input type="checkbox" checked={value} onChange={(e) => save.mutate(e.target.checked)} />
        <span><strong>Ne pas apparaître dans les recherches</strong> : on ne pourra plus te trouver par ton nom pour t'inviter dans un groupe, et tu n'apparais pas dans les suggestions de connexions. Ton adresse e-mail n'est jamais montrée.</span>
      </label>
      <ErrorAlert error={save.error} />
      <NetworkPrivacy />
    </section>
  );
}
