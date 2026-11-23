import { createBrowserRouter, Link, Navigate, RouterProvider } from "react-router";
import { GuestOnly, RequireAuth, RequireRole } from "./auth/guards";
import { AppLayout, AuthLayout } from "./components/Layout";
import { AdminInvitePage } from "./pages/admin/AdminInvitePage";
import { AdminSyncPage } from "./pages/admin/AdminSyncPage";
import { AdminUsersPage } from "./pages/admin/AdminUsersPage";
import { ChangeGroupPage } from "./pages/ChangeGroupPage";
import { ChangePasswordPage } from "./pages/ChangePasswordPage";
import { DelegatePage } from "./pages/DelegatePage";
import { ForgotPasswordPage } from "./pages/ForgotPasswordPage";
import { InvitationPage } from "./pages/InvitationPage";
import { LandingPage } from "./pages/landing/LandingPage";
import { LoginPage } from "./pages/LoginPage";
import { ProfilePage } from "./pages/ProfilePage";
import { MemberPage, MyProfileRedirect } from "./network/MemberPage";
import { NetworkPage } from "./network/NetworkPage";
import { NetworkPostPage } from "./network/posts";
import { SearchPage } from "./search/SearchPage";
import { NotificationsPage, OpenNotificationPage } from "./notifications/NotificationsUI";
import { CourseFormPage, CoursesPage, ToDoPage } from "./classroom/CoursesPages";
import { CoursePage } from "./classroom/CoursePage";
import { AssignmentFormPage, AssignmentPage } from "./classroom/AssignmentPage";
import { AdminClassroomPage } from "./classroom/AdminClassroom";
import { RegisterPage } from "./pages/RegisterPage";
import { VerificationPage } from "./pages/VerificationPage";
import { ResourcesHomePage, SubjectPage } from "./resources/BrowsePages";
import { DepositPage } from "./resources/DepositPage";
import { MyResourcesPage } from "./resources/ManagePages";
import { AnnouncementPage } from "./announcements/AnnouncementPage";
import { ComposePage } from "./announcements/ComposePage";
import { FeedPage } from "./announcements/FeedPage";
import { TeacherHomePage } from "./announcements/TeacherHomePage";
import { AdminAnnouncementsPage, AdminResourcesPage } from "./pages/admin/AdminContentPages";
import { AdminDashboardPage } from "./pages/admin/AdminDashboardPage";
import { useCurrentUser } from "./auth/session";
import { CommunityPage, ManagePage } from "./communities/CommunityPage";
import { ClubsPage, GroupsPage, NewCommunityPage, PostPage } from "./communities/DirectoryPages";
import { AdminCommunitiesPage } from "./pages/admin/AdminCommunitiesPage";
import { ExpiredAnnouncementsPage, ModerationPage, MyAnnouncementsPage } from "./announcements/ManagePages";
import { ResourcePage } from "./resources/ResourcePage";
import { WeekPage } from "./timetable/WeekPage";
import { RoomPage, RoomsPage } from "./timetable/RoomsPages";
import { AdminClosuresPage, AdminRoomsPage } from "./pages/admin/AdminRoomsPage";
import { AppError } from "./components/AppError";
import { ConfirmHost, Toaster } from "./components/Feedback";

const router = createBrowserRouter([
  {
    element: <GuestOnly />,
    errorElement: <AppError />,
    children: [
      { path: "/connexion", element: <LoginPage /> },
      { path: "/inscription", element: <RegisterPage /> },
      { path: "/mot-de-passe-oublie", element: <ForgotPasswordPage /> },
    ],
  },
  { path: "/invitation", element: <InvitationPage /> },
  { path: "/accueil", element: <LandingPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppLayout />,
        errorElement: <AppError />,
        children: [{ errorElement: <AppError />, children: [
          { path: "/", element: <HomeRoute /> },
          { path: "/annonces/nouvelle", element: <ComposePage /> },
          { path: "/annonces/mes-annonces", element: <MyAnnouncementsPage /> },
          { path: "/annonces/expirees", element: <ExpiredAnnouncementsPage /> },
          { path: "/annonces/:id", element: <AnnouncementPage /> },
          { path: "/annonces/:id/modifier", element: <ComposePage /> },
          { path: "/moderation", element: <ModerationPage /> },
          { path: "/clubs", element: <ClubsPage /> },
          { path: "/clubs/nouveau", element: <NewCommunityPage kind="Club" /> },
          { path: "/clubs/:slug", element: <CommunityPage kind="Club" /> },
          { path: "/clubs/:slug/gerer", element: <ManagePage kind="Club" /> },
          { path: "/groupes", element: <GroupsPage /> },
          { path: "/groupes/nouveau", element: <NewCommunityPage kind="Groupe" /> },
          { path: "/groupes/:slug", element: <CommunityPage kind="Groupe" /> },
          { path: "/groupes/:slug/gerer", element: <ManagePage kind="Groupe" /> },
          { path: "/publications/:id", element: <PostPage /> },
          { path: "/emploi-du-temps", element: <WeekPage /> },
          { path: "/salles", element: <RoomsPage /> },
          { path: "/salles/:key", element: <RoomPage /> },
          { path: "/emploi-du-temps/salles", element: <Navigate to="/salles" replace /> },
          { path: "/parametres", element: <ProfilePage /> },
          { path: "/profil", element: <MyProfileRedirect /> },
          { path: "/membres/:handle", element: <MemberPage /> },
          { path: "/reseau", element: <NetworkPage /> },
          { path: "/recherche", element: <SearchPage /> },
          { path: "/notifications", element: <NotificationsPage /> },
          { path: "/notifications/:id", element: <OpenNotificationPage /> },
          { path: "/cours", element: <CoursesPage /> },
          { path: "/cours/nouveau", element: <CourseFormPage /> },
          { path: "/cours/a-rendre", element: <ToDoPage /> },
          { path: "/cours/:id", element: <CoursePage /> },
          { path: "/cours/:id/modifier", element: <CourseFormPage /> },
          { path: "/cours/:id/devoirs/nouveau", element: <AssignmentFormPage /> },
          { path: "/cours/:id/devoirs/:aid", element: <AssignmentPage /> },
          { path: "/cours/:id/devoirs/:aid/modifier", element: <AssignmentFormPage /> },
          { path: "/reseau/publications/:id", element: <NetworkPostPage /> },
          { path: "/ressources", element: <ResourcesHomePage /> },
          { path: "/ressources/matiere/:subject", element: <SubjectPage /> },
          { path: "/ressources/deposer", element: <DepositPage /> },
          { path: "/ressources/mes-depots", element: <MyResourcesPage /> },
          { path: "/ressources/moderation", element: <Navigate to="/moderation" replace /> },
          { path: "/ressources/:id", element: <ResourcePage /> },
          { path: "/ressources/:id/modifier", element: <DepositPage /> },
          { path: "/verification", element: <VerificationPage /> },
          { path: "/classe", element: <ChangeGroupPage /> },
          { path: "/mot-de-passe", element: <ChangePasswordPage /> },
          {
            element: <RequireRole roles={["Delegue"]} verified />,
            children: [{ path: "/delegue", element: <DelegatePage /> }],
          },
          {
            element: <RequireRole roles={["Admin"]} />,
            children: [
              { path: "/admin", element: <AdminDashboardPage /> },
              { path: "/admin/annonces", element: <AdminAnnouncementsPage /> },
              { path: "/admin/moderation", element: <ModerationPage /> },
              { path: "/admin/ressources", element: <AdminResourcesPage /> },
              { path: "/admin/clubs", element: <AdminCommunitiesPage /> },
              { path: "/admin/comptes", element: <AdminUsersPage /> },
              { path: "/admin/invitations", element: <AdminInvitePage /> },
              { path: "/admin/synchro", element: <AdminSyncPage /> },
              { path: "/admin/salles", element: <AdminRoomsPage /> },
              { path: "/admin/classroom", element: <AdminClassroomPage /> },
              { path: "/admin/classroom/nouveau-cours", element: <CourseFormPage admin /> },
              { path: "/admin/jours-sans-cours", element: <AdminClosuresPage /> },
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

/** Accueil selon le rôle : tableau de bord admin, tableau de bord enseignant, fil pour les étudiants. */
function HomeRoute() {
  const user = useCurrentUser();
  if (user.role === "Admin") return <Navigate to="/admin" replace />;
  if (user.role === "Enseignant") return <TeacherHomePage />;
  return <FeedPage />;
}

export function App() {
  return (
    <>
      <RouterProvider router={router} />
      <Toaster />
      <ConfirmHost />
    </>
  );
}
