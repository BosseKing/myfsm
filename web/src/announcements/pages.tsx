import { Navigate } from "react-router";
import { useCurrentUser } from "../auth/session";
import { FeedPage } from "./FeedPage";
import { TeacherHomePage } from "./TeacherHomePage";

export { AnnouncementPage } from "./AnnouncementPage";
export { ComposePage } from "./ComposePage";
export { ExpiredAnnouncementsPage, ModerationPage, MyAnnouncementsPage } from "./ManagePages";

/** Accueil selon le rôle : tableau de bord admin, tableau de bord enseignant, fil pour les étudiants. */
export function HomeRoute() {
  const user = useCurrentUser();
  if (user.role === "Admin") return <Navigate to="/admin" replace />;
  return user.role === "Enseignant" ? <TeacherHomePage /> : <FeedPage />;
}
