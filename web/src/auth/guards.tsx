import { Navigate, Outlet, useLocation } from "react-router";
import type { components } from "../api/schema";
import { AppLoading } from "../components/Feedback";
import { useSession } from "./session";

type Role = components["schemas"]["UserRole"];

/**
 * Exige une connexion. Un compte « incomplet » est renvoyé vers la seule page utile :
 * changement de mot de passe obligatoire, ou choix de classe (nouvelle année universitaire).
 */
export function RequireAuth() {
  const session = useSession();
  const location = useLocation();

  if (session.status === "loading") return <AppLoading />;
  if (session.status === "anonymous") {
    // Un visiteur qui arrive sur la racine découvre d'abord l'application.
    if (location.pathname === "/") return <Navigate to="/accueil" replace />;
    return <Navigate to="/connexion" replace state={{ from: location.pathname + location.search }} />;
  }

  const { user } = session;
  if (user.mustChangePassword && location.pathname !== "/mot-de-passe") {
    return <Navigate to="/mot-de-passe" replace />;
  }
  if (!user.mustChangePassword && user.mustReselectGroup && location.pathname !== "/classe") {
    return <Navigate to="/classe" replace />;
  }
  return <Outlet />;
}

export function RequireRole({ roles, verified }: { roles: Role[]; verified?: boolean }) {
  const session = useSession();
  if (session.status !== "authenticated") return null;
  const { user } = session;
  if (!roles.includes(user.role) || (verified && !user.isVerified)) return <Navigate to="/" replace />;
  return <Outlet />;
}

/** Pages publiques : un utilisateur connecté est renvoyé vers son profil. */
export function GuestOnly() {
  const session = useSession();
  const location = useLocation();
  if (session.status === "loading") return <AppLoading />;
  if (session.status === "authenticated") {
    const from = (location.state as { from?: string } | null)?.from;
    return <Navigate to={from ?? "/"} replace />;
  }
  return <Outlet />;
}
