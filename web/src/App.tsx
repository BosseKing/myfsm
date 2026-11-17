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
import { RegisterPage } from "./pages/RegisterPage";
import { VerificationPage } from "./pages/VerificationPage";
import { TodayPage } from "./timetable/TodayPage";
import { WeekPage } from "./timetable/WeekPage";

const router = createBrowserRouter([
  {
    element: <GuestOnly />,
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
        children: [
          { path: "/", element: <TodayPage /> },
          { path: "/emploi-du-temps", element: <WeekPage /> },
          { path: "/profil", element: <ProfilePage /> },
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
              { path: "/admin", element: <Navigate to="/admin/comptes" replace /> },
              { path: "/admin/comptes", element: <AdminUsersPage /> },
              { path: "/admin/invitations", element: <AdminInvitePage /> },
              { path: "/admin/synchro", element: <AdminSyncPage /> },
            ],
          },
        ],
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
  return <RouterProvider router={router} />;
}
