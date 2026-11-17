import type { ReactNode } from "react";
import { NavLink, Outlet, Link } from "react-router";
import { useCurrentUser } from "../auth/session";
import { useLogout } from "../auth/useAuthActions";
import { Button } from "./ui";

/** Mise en page des pages connectées : en-tête, navigation (barre du bas sur mobile). */
export function AppLayout() {
  const user = useCurrentUser();
  const logout = useLogout();
  const incomplete = user.mustChangePassword || user.mustReselectGroup;
  const isDelegate = user.role === "Delegue" && user.isVerified;
  const isAdmin = user.role === "Admin";

  return (
    <div className={incomplete ? "" : "has-bottom-nav"}>
      <header className="app-header">
        <Link to="/" className="brand">
          <img src="/icon.svg" alt="" /> myFsm
        </Link>
        {!incomplete && (
          <nav className="main-nav" aria-label="Navigation principale">
            <NavItem to="/" icon="☀️" end>Aujourd'hui</NavItem>
            <NavItem to="/emploi-du-temps" icon="🗓️">Semaine</NavItem>
            <NavItem to="/profil" icon="👤">Profil</NavItem>
            {isDelegate && <NavItem to="/delegue" icon="🧑‍🏫">Ma classe</NavItem>}
            {isAdmin && <NavItem to="/admin/comptes" icon="👥">Comptes</NavItem>}
            {isAdmin && <NavItem to="/admin/invitations" icon="✉️">Invitations</NavItem>}
            {isAdmin && <NavItem to="/admin/synchro" icon="🔄">Synchro</NavItem>}
          </nav>
        )}
        <span className="header-spacer" />
        <span className="header-user">{user.firstName}</span>
        <Button variant="secondary" size="small" onClick={() => logout.mutate()} loading={logout.isPending}>
          Déconnexion
        </Button>
      </header>
      <Outlet />
    </div>
  );
}

function NavItem({ to, icon, end, children }: { to: string; icon: string; end?: boolean; children: ReactNode }) {
  return (
    <NavLink to={to} end={end}>
      <span className="nav-icon" aria-hidden>{icon}</span>
      {children}
    </NavLink>
  );
}

/** Mise en page des pages publiques (connexion, inscription…). */
export function AuthLayout({ children, subtitle }: { children: ReactNode; subtitle?: string }) {
  return (
    <main className="auth-shell">
      <div className="auth-brand">
        <Link to="/accueil" aria-label="Accueil myFsm">
          <img src="/icon.svg" alt="" />
          <strong>myFsm</strong>
        </Link>
        <span>{subtitle ?? "Faculté des Sciences de Monastir"}</span>
      </div>
      <div className="auth-card">{children}</div>
    </main>
  );
}
