import type { ComponentType } from "react";
import { createBrowserRouter, Link, Navigate, RouterProvider } from "react-router";
import { GuestOnly, RequireAuth, RequireRole } from "./auth/guards";
import { AppError } from "./components/AppError";
import { ConfirmHost, Toaster } from "./components/Feedback";
import { AppLayout, AuthLayout } from "./components/Layout";
import { LandingPage } from "./pages/landing/LandingPage";
import { LoginPage } from "./pages/LoginPage";

/**
 * Page chargée à la demande (un fichier par partie de l'appli) : la page de connexion et l'en-tête ne téléchargent
 * pas le code des cours, de l'administration, des clubs… avant qu'on y aille.
 */
function page<M, P extends object>(load: () => Promise<M>, pick: (m: M) => ComponentType<P>, props?: P) {
  return {
    lazy: async () => {
      const Component = pick(await load());
      return { Component: () => <Component {...(props ?? ({} as P))} /> };
    },
  };
}

const announcements = () => import("./announcements/pages");
const communities = () => import("./communities/pages");
const classroom = () => import("./classroom/pages");
const network = () => import("./network/pages");
const resources = () => import("./resources/pages");
const admin = () => import("./pages/admin/pages");
const account = () => import("./pages/accountPages");
const timetable = () => import("./timetable/pages");

// L'accueil (fil) est la page suivante presque toujours : son code est préchargé dès que le navigateur est libre.
if (typeof window !== "undefined") {
  const preload = () => void announcements();
  if ("requestIdleCallback" in window) window.requestIdleCallback(preload, { timeout: 3000 }); else setTimeout(preload, 1500);
}

const router = createBrowserRouter([
  {
    element: <GuestOnly />,
    errorElement: <AppError />,
    children: [
      { path: "/connexion", element: <LoginPage /> },
      { path: "/inscription", ...page(account, (m) => m.RegisterPage) },
      { path: "/mot-de-passe-oublie", ...page(account, (m) => m.ForgotPasswordPage) },
    ],
  },
  { path: "/invitation", ...page(account, (m) => m.InvitationPage) },
  { path: "/accueil", element: <LandingPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppLayout />,
        errorElement: <AppError />,
        children: [{ errorElement: <AppError />, children: [
          { path: "/", ...page(announcements, (m) => m.HomeRoute) },
          { path: "/annonces/nouvelle", ...page(announcements, (m) => m.ComposePage) },
          { path: "/annonces/mes-annonces", ...page(announcements, (m) => m.MyAnnouncementsPage) },
          { path: "/annonces/expirees", ...page(announcements, (m) => m.ExpiredAnnouncementsPage) },
          { path: "/annonces/:id", ...page(announcements, (m) => m.AnnouncementPage) },
          { path: "/annonces/:id/modifier", ...page(announcements, (m) => m.ComposePage) },
          { path: "/moderation", ...page(announcements, (m) => m.ModerationPage) },
          { path: "/clubs", ...page(communities, (m) => m.ClubsPage) },
          { path: "/clubs/nouveau", ...page(communities, (m) => m.NewCommunityPage, { kind: "Club" }) },
          { path: "/clubs/:slug", ...page(communities, (m) => m.CommunityPage, { kind: "Club" }) },
          { path: "/clubs/:slug/gerer", ...page(communities, (m) => m.ManagePage, { kind: "Club" }) },
          { path: "/groupes", ...page(communities, (m) => m.GroupsPage) },
          { path: "/groupes/nouveau", ...page(communities, (m) => m.NewCommunityPage, { kind: "Groupe" }) },
          { path: "/groupes/:slug", ...page(communities, (m) => m.CommunityPage, { kind: "Groupe" }) },
          { path: "/groupes/:slug/gerer", ...page(communities, (m) => m.ManagePage, { kind: "Groupe" }) },
          { path: "/publications/:id", ...page(communities, (m) => m.PostPage) },
          { path: "/emploi-du-temps", ...page(timetable, (m) => m.WeekPage) },
          { path: "/salles", ...page(timetable, (m) => m.RoomsPage) },
          { path: "/salles/:key", ...page(timetable, (m) => m.RoomPage) },
          { path: "/emploi-du-temps/salles", element: <Navigate to="/salles" replace /> },
          { path: "/parametres", ...page(account, (m) => m.ProfilePage) },
          { path: "/profil", ...page(network, (m) => m.MyProfileRedirect) },
          { path: "/membres/:handle", ...page(network, (m) => m.MemberPage) },
          { path: "/reseau", ...page(network, (m) => m.NetworkPage) },
          { path: "/recherche", ...page(network, (m) => m.SearchPage) },
          { path: "/notifications", ...page(network, (m) => m.NotificationsPage) },
          { path: "/notifications/:id", ...page(network, (m) => m.OpenNotificationPage) },
          { path: "/cours", ...page(classroom, (m) => m.CoursesPage) },
          { path: "/cours/nouveau", ...page(classroom, (m) => m.CourseFormPage) },
          { path: "/cours/a-rendre", ...page(classroom, (m) => m.ToDoPage) },
          { path: "/cours/:id", ...page(classroom, (m) => m.CoursePage) },
          { path: "/cours/:id/modifier", ...page(classroom, (m) => m.CourseFormPage) },
          { path: "/cours/:id/devoirs/nouveau", ...page(classroom, (m) => m.AssignmentFormPage) },
          { path: "/cours/:id/devoirs/:aid", ...page(classroom, (m) => m.AssignmentPage) },
          { path: "/cours/:id/devoirs/:aid/modifier", ...page(classroom, (m) => m.AssignmentFormPage) },
          { path: "/reseau/publications/:id", ...page(network, (m) => m.NetworkPostPage) },
          { path: "/ressources", ...page(resources, (m) => m.ResourcesHomePage) },
          { path: "/ressources/matiere/:subject", ...page(resources, (m) => m.SubjectPage) },
          { path: "/ressources/deposer", ...page(resources, (m) => m.DepositPage) },
          { path: "/ressources/mes-depots", ...page(resources, (m) => m.MyResourcesPage) },
          { path: "/ressources/moderation", element: <Navigate to="/moderation" replace /> },
          { path: "/ressources/:id", ...page(resources, (m) => m.ResourcePage) },
          { path: "/ressources/:id/modifier", ...page(resources, (m) => m.DepositPage) },
          { path: "/verification", ...page(account, (m) => m.VerificationPage) },
          { path: "/classe", ...page(account, (m) => m.ChangeGroupPage) },
          { path: "/mot-de-passe", ...page(account, (m) => m.ChangePasswordPage) },
          {
            element: <RequireRole roles={["Delegue"]} verified />,
            children: [{ path: "/delegue", ...page(account, (m) => m.DelegatePage) }],
          },
          {
            element: <RequireRole roles={["Admin"]} />,
            children: [
              { path: "/admin", ...page(admin, (m) => m.AdminDashboardPage) },
              { path: "/admin/annonces", ...page(admin, (m) => m.AdminAnnouncementsPage) },
              { path: "/admin/moderation", ...page(announcements, (m) => m.ModerationPage) },
              { path: "/admin/ressources", ...page(admin, (m) => m.AdminResourcesPage) },
              { path: "/admin/clubs", ...page(admin, (m) => m.AdminCommunitiesPage) },
              { path: "/admin/comptes", ...page(admin, (m) => m.AdminUsersPage) },
              { path: "/admin/invitations", ...page(admin, (m) => m.AdminInvitePage) },
              { path: "/admin/synchro", ...page(admin, (m) => m.AdminSyncPage) },
              { path: "/admin/salles", ...page(admin, (m) => m.AdminRoomsPage) },
              { path: "/admin/classroom", ...page(classroom, (m) => m.AdminClassroomPage) },
              { path: "/admin/classroom/nouveau-cours", ...page(classroom, (m) => m.CourseFormPage, { admin: true }) },
              { path: "/admin/jours-sans-cours", ...page(admin, (m) => m.AdminClosuresPage) },
              { path: "/admin/trafic", ...page(admin, (m) => m.AdminTrafficPage) },
            ],
          },
        ] }],
      },
    ],
  },
  {
    path: "*",
    element: (
      <AuthLayout>
        <div className="card">
          <h1>Page introuvable</h1>
          <p className="muted">Cette adresse n'existe pas.</p>
          <Link className="btn" to="/">Retour à l'accueil</Link>
        </div>
      </AuthLayout>
    ),
  },
]);

export function App() {
  return (
    <>
      <RouterProvider router={router} />
      <Toaster />
      <ConfirmHost />
    </>
  );
}
