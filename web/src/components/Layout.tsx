import type { ReactNode } from "react";
import { Link, NavLink, Outlet, useLocation } from "react-router";
import { useUnreadCount } from "../announcements/announcements";
import { isStudent, useCurrentUser } from "../auth/session";
import { useLogout } from "../auth/useAuthActions";
import { Icon, type IconName } from "./Icon";
import { Button } from "./ui";

/** Mise en page des pages connectées : en-tête, navigation (barre d'onglets en bas sur mobile). */
export function AppLayout() {
  const user = useCurrentUser();
  const logout = useLogout();
  const location = useLocation();
  const incomplete = user.mustChangePassword || user.mustReselectGroup;
  const isDelegate = user.role === "Delegue" && user.isVerified;
  const isAdmin = user.role === "Admin";
  const inAdmin = location.pathname.startsWith("/admin");
  const unread = useUnreadCount(!incomplete && (!isStudent(user) || user.isVerified));
  const count = location.pathname === "/" ? 0 : unread.data?.count ?? 0;

  return (
    <div className={incomplete ? "" : "has-bottom-nav"}>
      <header className="app-header">
        <Link to="/" className="brand">
          <img src="/icon.svg" alt="" /> myFsm
        </Link>
        {!incomplete && (
          <nav className="main-nav" aria-label="Navigation principale">
            <NavItem to="/" icon="home" end count={count}>Accueil</NavItem>
            <NavItem to="/emploi-du-temps" icon="calendar">Emploi du temps</NavItem>
            <NavItem to="/ressources" icon="book">Ressources</NavItem>
            {isDelegate && <NavItem to="/delegue" icon="users">Ma classe</NavItem>}
            {isAdmin && <NavItem to="/admin" icon="shield" active={inAdmin}>Admin</NavItem>}
            <NavItem to="/profil" icon="user">Profil</NavItem>
          </nav>
        )}
        <span className="header-spacer" />
        <span className="header-user">{user.firstName}</span>
        <Button variant="secondary" size="small" onClick={() => logout.mutate()} loading={logout.isPending}>
          Déconnexion
        </Button>
      </header>
      {isAdmin && inAdmin && !incomplete && (
        <nav className="sub-nav" aria-label="Administration">
          <NavLink to="/admin/comptes">Comptes</NavLink>
          <NavLink to="/admin/invitations">Invitations</NavLink>
          <NavLink to="/admin/synchro">Synchro</NavLink>
          <NavLink to="/moderation">Modération</NavLink>
        </nav>
      )}
      <Outlet />
    </div>
  );
}

function NavItem({ to, icon, end, active, count = 0, children }: {
  to: string; icon: IconName; end?: boolean; active?: boolean; count?: number; children: ReactNode;
}) {
  return (
    <NavLink to={to} end={end} className={({ isActive }) => (isActive || active ? "active" : undefined)}>
      <span className="nav-icon">
        <Icon name={icon} size={22} />
        {count > 0 && <span className="nav-count" aria-label={`${count} nouveautés`}>{count > 99 ? "99+" : count}</span>}
      </span>
      <span>{children}</span>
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
