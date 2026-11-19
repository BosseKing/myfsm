import { useEffect, useState, type ReactNode } from "react";
import { Link, NavLink, Outlet, useLocation } from "react-router";
import { useUnreadCount } from "../announcements/announcements";
import { isStudent, useCurrentUser } from "../auth/session";
import { useLogout } from "../auth/useAuthActions";
import { Icon, type IconName } from "./Icon";
import { Button } from "./ui";

/**
 * Pages connectées : une interface par rôle.
 * - Admin : espace d'administration à part (menu latéral, voir AdminShell).
 * - Enseignant : Accueil (tableau de bord), Annonces, Ressources, Profil.
 * - Étudiant / délégué : Accueil (fil), Emploi du temps, Ressources, Ma classe (délégué), Profil.
 * Sur mobile, la navigation devient une barre d'onglets en bas (5 au plus).
 */
export function AppLayout() {
  const user = useCurrentUser();
  const incomplete = user.mustChangePassword || user.mustReselectGroup;
  if (user.role === "Admin" && !incomplete) return <AdminShell />;
  return <MemberShell />;
}

function MemberShell() {
  const user = useCurrentUser();
  const logout = useLogout();
  const location = useLocation();
  const incomplete = user.mustChangePassword || user.mustReselectGroup;
  const isDelegate = user.role === "Delegue" && user.isVerified;
  const isTeacher = user.role === "Enseignant";
  const unread = useUnreadCount(!incomplete && !isTeacher && (!isStudent(user) || user.isVerified));
  const count = location.pathname === "/" ? 0 : unread.data?.count ?? 0;
  const inCommunities = /^\/(clubs|groupes|publications)/.test(location.pathname);

  return (
    <div className={incomplete ? "" : "has-bottom-nav"}>
      <header className="app-header">
        <Link to="/" className="brand">
          <img src="/icon.svg" alt="" /> myFsm
        </Link>
        {!incomplete && (
          <nav className="main-nav" aria-label="Navigation principale">
            <NavItem to="/" icon="home" end count={count}>Accueil</NavItem>
            {isTeacher
              ? <NavItem to="/annonces/mes-annonces" icon="feed" active={location.pathname.startsWith("/annonces")}>Annonces</NavItem>
              : <NavItem to="/emploi-du-temps" icon="calendar"><span className="label-long">Emploi du temps</span><span className="label-short">Emploi</span></NavItem>}
            <NavItem to="/ressources" icon="book">Ressources</NavItem>
            <NavItem to="/clubs" icon="sparkles" active={inCommunities}>Clubs</NavItem>
            {isDelegate && <NavItem to="/delegue" icon="users" className="nav-desktop-only">Ma classe</NavItem>}
            <NavItem to="/profil" icon="user">Profil</NavItem>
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

const ADMIN_NAV: [string, IconName, string][] = [
  ["/admin", "home", "Tableau de bord"],
  ["/admin/comptes", "users", "Comptes"],
  ["/admin/invitations", "mail", "Invitations"],
  ["/admin/annonces", "feed", "Annonces"],
  ["/admin/moderation", "flag", "Modération"],
  ["/admin/ressources", "book", "Ressources"],
  ["/admin/clubs", "sparkles", "Clubs et groupes"],
  ["/admin/synchro", "sync", "Synchro EduPage"],
];

/** Espace d'administration : menu latéral sur ordinateur, menu déroulant sur mobile, pages denses et sobres. */
function AdminShell() {
  const user = useCurrentUser();
  const logout = useLogout();
  const location = useLocation();
  const [open, setOpen] = useState(false);
  useEffect(() => setOpen(false), [location.pathname]);
  const current = ADMIN_NAV.find(([to]) => (to === "/admin" ? location.pathname === "/admin" : location.pathname.startsWith(to)));

  return (
    <div className="admin-shell">
      <aside className={`admin-side${open ? " is-open" : ""}`}>
        <div className="admin-brand">
          <Link to="/admin" className="brand"><img src="/icon.svg" alt="" /> myFsm</Link>
          <span className="admin-tag">Administration</span>
          <button type="button" className="icon-btn admin-menu-btn" aria-expanded={open} aria-controls="admin-nav"
            aria-label={open ? "Fermer le menu" : "Ouvrir le menu"} onClick={() => setOpen(!open)}>
            <Icon name={open ? "x" : "menu"} size={18} />
          </button>
        </div>
        {!open && current && <p className="admin-current">{current[2]}</p>}
        <nav id="admin-nav" className="admin-nav" aria-label="Administration">
          {ADMIN_NAV.map(([to, icon, label]) => (
            <NavLink key={to} to={to} end={to === "/admin"}><Icon name={icon} size={18} /> {label}</NavLink>
          ))}
          <span className="admin-nav-sep" />
          <NavLink to="/annonces/nouvelle"><Icon name="plus" size={18} /> Publier une annonce</NavLink>
          <NavLink to="/profil"><Icon name="user" size={18} /> {user.firstName} {user.lastName}</NavLink>
          <button type="button" className="admin-logout" onClick={() => logout.mutate()} disabled={logout.isPending}>
            <Icon name="arrowRight" size={18} /> Déconnexion
          </button>
        </nav>
      </aside>
      <div className="admin-main">
        <Outlet />
      </div>
    </div>
  );
}

function NavItem({ to, icon, end, active, count = 0, className, children }: {
  to: string; icon: IconName; end?: boolean; active?: boolean; count?: number; className?: string; children: ReactNode;
}) {
  return (
    <NavLink to={to} end={end} className={({ isActive }) => [isActive || active ? "active" : "", className ?? ""].join(" ").trim() || undefined}>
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
