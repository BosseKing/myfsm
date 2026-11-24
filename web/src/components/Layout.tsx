import { useEffect, useState, type ReactNode } from "react";
import { createPortal } from "react-dom";
import { Link, NavLink, Outlet, useLocation } from "react-router";
import { useUnreadCount } from "../announcements/announcements";
import { isStudent, useCurrentUser } from "../auth/session";
import { useLogout } from "../auth/useAuthActions";
import { roleLabels } from "../format";
import { Icon, type IconName } from "./Icon";
import { Menu } from "./Menu";
import { PersonAvatar } from "./Social";
import { ThemeSwitch } from "./ThemeSwitch";
import { FacultyMark, useFsmBranding } from "./branding";
import { useRoomsEnabled } from "../timetable/rooms";
import { useMediaSession } from "../network/media";
import { HeaderSearch } from "../search/SearchBox";
import { useMyProfile, useNetworkSummary } from "../network/network";
import { AdminNotificationsLink, NotificationBell } from "../notifications/NotificationsUI";
import { PublishButton } from "./PublishMenu";
import { useNotificationsRealtime } from "../notifications/notifications";
import { useClassroomMe } from "../classroom/classroom";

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

/**
 * En-tête façon réseau social.
 * - Ordinateur (barre sur toute la largeur) : Accueil · Emploi du temps (Ma semaine | Salles libres) · Réseau · Cours · Ressources ·
 *   Plus ▾ (Salles libres, Clubs, Groupes, Ma classe, Mes dépôts) · Notifications · Moi ▾.
 * - Mobile, 5 onglets en bas : Accueil · Emploi du temps (sous-onglets Ma semaine | Salles) · Réseau · Ressources · Menu
 *   (Clubs, Groupes, Ma classe, Paramètres). Les salles libres restent ainsi à un geste.
 */
function MemberShell() {
  const user = useCurrentUser();
  const location = useLocation();
  const incomplete = user.mustChangePassword || user.mustReselectGroup;
  const isDelegate = user.role === "Delegue" && user.isVerified;
  const isTeacher = user.role === "Enseignant";
  const unread = useUnreadCount(!incomplete && !isTeacher && (!isStudent(user) || user.isVerified));
  const count = location.pathname === "/" ? 0 : unread.data?.count ?? 0;
  const roomsEnabled = useRoomsEnabled();
  const network = useNetworkSummary();
  const classroom = useClassroomMe(!incomplete).data?.showNav ?? false;
  useMediaSession();
  useNotificationsRealtime(!incomplete);
  const inRooms = location.pathname.startsWith("/salles");
  useScrollToHash();

  return (
    <div className={incomplete ? "" : "has-bottom-nav"}>
      <header className="app-header">
        <div className="header-inner">
          <Link to="/" className="brand" aria-label="myFsm, accueil">
            <img src="/icon.svg" alt="" /> <span className="brand-name">myFsm</span>
          </Link>
          {!incomplete && (
            <HeaderSearch />
          )}
          <span className="header-spacer" />
          {!incomplete && (
            <nav className="main-nav" aria-label="Navigation principale">
              <NavItem to="/" icon="home" end count={count}>Accueil</NavItem>
              {isTeacher
                ? <NavItem to="/annonces/mes-annonces" icon="feed" active={location.pathname.startsWith("/annonces")}>Annonces</NavItem>
                : <NavItem to="/emploi-du-temps" icon="calendar" active={inRooms}><span className="label-long">Emploi du temps</span><span className="label-short">Emploi</span></NavItem>}
              <NavItem to="/reseau" icon="group" count={network.data?.receivedRequests ?? 0} active={/^\/(reseau|membres)/.test(location.pathname)}>Réseau</NavItem>
              {classroom && <NavItem to="/cours" icon="columns" className="nav-desktop-only">Cours</NavItem>}
              <NavItem to="/ressources" icon="book">Ressources</NavItem>
              <MoreMenu isDelegate={isDelegate} rooms={roomsEnabled} student={!isTeacher} />
              <MobileMenu isDelegate={isDelegate} rooms={isTeacher && roomsEnabled} courses={classroom} />
            </nav>
          )}
          {!incomplete && <PublishButton />}
          {!incomplete && <NotificationBell />}
          <MeMenu />
        </div>
      </header>
      <Outlet />
    </div>
  );
}

/** Lien « …#commentaires » : défile jusqu'à l'ancre une fois la page chargée (contenu chargé après coup). */
function useScrollToHash() {
  const location = useLocation();
  useEffect(() => {
    if (!location.hash) return;
    let tries = 0;
    const timer = setInterval(() => {
      const el = document.getElementById(decodeURIComponent(location.hash.slice(1)));
      if (el) { el.scrollIntoView({ block: "start" }); clearInterval(timer); } else if (++tries > 20) clearInterval(timer);
    }, 150);
    return () => clearInterval(timer);
  }, [location.key, location.hash]);
}

/** Onglet « Menu » (mobile) : feuille avec les pages qui n'ont pas d'onglet. */
function MobileMenu({ isDelegate, rooms, courses }: { isDelegate: boolean; rooms: boolean; courses: boolean }) {
  const location = useLocation();
  const [open, setOpen] = useState(false);
  const fsm = useFsmBranding();
  useEffect(() => setOpen(false), [location.pathname]);
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [open]);
  const links: [string, IconName, string][] = [
    ...(courses ? [["/cours", "columns", "Mes cours"] as [string, IconName, string]] : []),
    ["/clubs", "ribbon", "Clubs"],
    ["/groupes", "users", "Groupes"],
    ...(rooms ? [["/salles", "door", "Salles libres"] as [string, IconName, string]] : []),
    ...(isDelegate ? [["/delegue", "users", "Ma classe"] as [string, IconName, string]] : []),
    ["/parametres", "settings", "Paramètres"],
  ];
  const active = links.some(([to]) => location.pathname.startsWith(to)) || location.pathname.startsWith("/publications");
  return (
    <>
      <button type="button" className={`nav-mobile-only nav-menu-btn${active || open ? " active" : ""}`} aria-expanded={open} aria-controls="mobile-menu"
        onClick={() => setOpen(!open)}>
        <span className="nav-icon"><Icon name={open ? "x" : "menu"} size={22} /></span>
        <span>Menu</span>
      </button>
      {open && createPortal(
        <>
          <div className="sheet-backdrop" onClick={() => setOpen(false)} />
          <div id="mobile-menu" className="mobile-sheet" role="menu" aria-label="Menu">
            {links.map(([to, icon, label]) => (
              <NavLink key={to} to={to} role="menuitem" className="mobile-sheet-item"><Icon name={icon} size={20} /> {label}</NavLink>
            ))}
            {fsm && <div className="mobile-sheet-faculty"><FacultyMark size={28} /></div>}
          </div>
        </>,
        document.body,
      )}
    </>
  );
}

/**
 * « Plus ▾ » (ordinateur) : les pages sans onglet, dans un menu déroulant (Salles libres, Clubs, Groupes, Ma classe,
 * Mes dépôts). Sur mobile, elles sont dans la feuille « Menu ».
 */
function MoreMenu({ isDelegate, rooms, student }: { isDelegate: boolean; rooms: boolean; student: boolean }) {
  const location = useLocation();
  const active = /^\/(salles|clubs|groupes|publications|delegue|ressources\/mes-depots)/.test(location.pathname);
  return (
    <Menu label="Plus de pages" className={`more-menu nav-desktop-only${active ? " active" : ""}`}
      trigger={<><span className="nav-icon"><Icon name="columns" size={22} /></span><span className="more-label">Plus <Icon name="chevronDown" size={14} /></span></>}
      items={[
        rooms && { label: "Salles libres", icon: "door", to: "/salles" },
        { label: "Clubs", icon: "ribbon", to: "/clubs" },
        { label: "Groupes", icon: "users", to: "/groupes" },
        isDelegate && { label: "Ma classe", icon: "users", to: "/delegue" },
        student && { label: "Mes dépôts", icon: "book", to: "/ressources/mes-depots" },
      ]} />
  );
}

/** Menu avatar « Moi ▾ » : profil, raccourcis du rôle, mot de passe, déconnexion. */
function MeMenu() {
  const user = useCurrentUser();
  const logout = useLogout();
  const name = `${user.firstName} ${user.lastName}`;
  const verified = !isStudent(user) || user.isVerified;
  const subtitle = user.group?.fullName ?? roleLabels[user.role];
  const me = useMyProfile();
  const avatar = me.data?.avatarSmallUrl;
  const fsm = useFsmBranding();
  return (
    <Menu label="Mon compte" className="me-menu"
      trigger={<><PersonAvatar name={name} url={avatar} size={32} /><span className="me-label">Moi <Icon name="chevronDown" size={14} /></span></>}
      header={
        <>
          <Link to={me.data ? `/membres/${me.data.handle}` : "/parametres"} className="menu-head">
            <PersonAvatar name={name} url={avatar} size={48} />
            <span><strong>{name}</strong><span className="muted small">{subtitle}</span></span>
          </Link>
          <div className="menu-theme"><span className="muted small">Apparence</span><ThemeSwitch compact /></div>
          {fsm && <div className="menu-faculty"><FacultyMark size={24} /></div>}
        </>
      }
      items={[
        me.data && { label: "Voir mon profil", icon: "user", to: `/membres/${me.data.handle}` },
        { label: "Paramètres", icon: "settings", to: "/parametres" },
        user.role === "Delegue" && user.isVerified && { label: "Ma classe", icon: "users", to: "/delegue" },
        verified && (user.role === "Delegue" || user.role === "Enseignant") && { label: "Mes annonces", icon: "feed", to: "/annonces/mes-annonces" },
        isStudent(user) && verified && { label: "Mes dépôts", icon: "book", to: "/ressources/mes-depots" },
        { label: "Changer de mot de passe", icon: "key", to: "/mot-de-passe" },
        { label: logout.isPending ? "Déconnexion…" : "Se déconnecter", icon: "logout", onSelect: () => logout.mutate() },
      ]} />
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
  ["/admin/jours-sans-cours", "calendar", "Jours sans cours"],
  ["/admin/salles", "pin", "Salles"],
  ["/admin/classroom", "columns", "Classroom"],
];

/** Espace d'administration : menu latéral sur ordinateur, menu déroulant sur mobile, pages denses et sobres. */
function AdminShell() {
  const user = useCurrentUser();
  const logout = useLogout();
  const location = useLocation();
  const [open, setOpen] = useState(false);
  useMediaSession();
  useNotificationsRealtime(true);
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
          <NavLink to="/notifications"><AdminNotificationsLink /></NavLink>
          <span className="admin-nav-sep" />
          <NavLink to="/annonces/nouvelle"><Icon name="plus" size={18} /> Publier une annonce</NavLink>
          <NavLink to="/parametres"><Icon name="user" size={18} /> {user.firstName} {user.lastName}</NavLink>
          <div className="admin-theme"><ThemeSwitch compact /></div>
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

/**
 * Pages publiques (connexion, inscription…). Ordinateur : panneau de présentation à gauche, formulaire à droite.
 * Mobile : logo et accroche au-dessus du formulaire.
 */
export function AuthLayout({ children, subtitle }: { children: ReactNode; subtitle?: string }) {
  return (
    <main className="auth-shell">
      <aside className="auth-panel" aria-label="myFsm">
        <Link to="/accueil" className="auth-logo" aria-label="Accueil myFsm">
          <img src="/icon.svg" alt="" /> <strong>myFsm</strong>
        </Link>
        <div className="auth-pitch">
          <h2>Le réseau des étudiants de la FSM.</h2>
          <ul>
            <li><Icon name="calendar" size={20} /> Ton emploi du temps, à jour chaque nuit</li>
            <li><Icon name="book" size={20} /> Cours, TD et examens partagés par ta promo</li>
            <li><Icon name="sparkles" size={20} /> Les annonces, les clubs et les groupes</li>
          </ul>
        </div>
        <p className="auth-foot">{subtitle && <span className="auth-foot-sub">{subtitle}</span>}<FacultyMark size={32} /></p>
      </aside>
      <div className="auth-side">
        <div className="auth-brand">
          <Link to="/accueil" aria-label="Accueil myFsm"><img src="/icon.svg" alt="" /><strong>myFsm</strong></Link>
          {subtitle && <span>{subtitle}</span>}
          <FacultyMark size={24} />
        </div>
        <div className="auth-card">{children}</div>
      </div>
    </main>
  );
}
