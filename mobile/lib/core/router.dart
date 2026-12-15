import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/announcements/announcement_page.dart';
import '../features/auth/forgot_password_page.dart';
import '../features/auth/login_page.dart';
import '../features/auth/register_page.dart';
import '../features/auth/verification_page.dart';
import '../features/auth/welcome_page.dart';
import '../features/classroom/assignment_pages.dart';
import '../features/classroom/classroom_pages.dart';
import '../features/communities/communities_pages.dart';
import '../features/communities/community_manage.dart';
import '../features/home/home_page.dart';
import '../features/moderation/moderation_page.dart';
import '../features/me/me_page.dart';
import '../features/network/network_pages.dart';
import '../features/notifications/notifications_page.dart';
import '../features/resources/deposit_page.dart';
import '../features/resources/resources_pages.dart';
import '../features/rooms/rooms_pages.dart';
import '../features/search/search_page.dart';
import '../features/settings/settings_page.dart';
import '../features/shell/app_shell.dart';
import '../features/shell/later_page.dart';
import '../features/shell/menu_page.dart';
import '../features/shell/publish_sheet.dart';
import '../features/account/account_pages.dart';
import '../features/announcements/compose_page.dart';
import '../features/timetable/week_page.dart';
import 'auth/session.dart';
import 'widgets/logo.dart';

const _public = {'/bienvenue', '/connexion', '/inscription', '/mot-de-passe-oublie'};

/// Titre de la page d'attente pour une page pas encore dans l'appli (mêmes chemins que le site).
String _laterTitle(String path) => switch (path) {
      _ when path.startsWith('/reseau') || path.startsWith('/membres') => 'Réseau',
      _ when path.startsWith('/admin') => 'Administration',
      _ when path.startsWith('/ressources') => 'Ressources',
      _ when path.startsWith('/annonces') => 'Annonce',
      _ when path.startsWith('/publications') => 'Publication',
      _ when path.startsWith('/clubs') => 'Clubs',
      _ when path.startsWith('/groupes') => 'Groupes',
      _ when path.startsWith('/cours') => 'Cours',
      _ when path.startsWith('/recherche') => 'Recherche',
      _ when path.startsWith('/parametres') => 'Paramètres',
      _ => 'myFsm',
    };

/// Chemins identiques au site : un lien de notification ouvre directement le bon écran.
final routerProvider = Provider<GoRouter>((ref) {
  final session = ValueNotifier<Session>(ref.read(sessionProvider));
  ref.listen(sessionProvider, (_, next) => session.value = next);
  ref.onDispose(session.dispose);

  return GoRouter(
    initialLocation: '/',
    refreshListenable: session,
    redirect: (context, state) {
      final loc = state.matchedLocation;
      return switch (session.value) {
        SessionLoading() => loc == '/chargement' ? null : '/chargement',
        SessionAnonymous() => _public.contains(loc) ? null : '/bienvenue',
        // Comme le site : nouveau mot de passe obligatoire, puis choix de la classe en début d'année.
        SessionAuthenticated(:final user) when user.mustChangePassword => loc == '/mot-de-passe' ? null : '/mot-de-passe',
        SessionAuthenticated(:final user) when user.mustReselectGroup => loc == '/classe' ? null : '/classe',
        SessionAuthenticated() => _public.contains(loc) || loc == '/chargement' ? '/' : null,
      };
    },
    errorBuilder: (context, state) => LaterPage(title: _laterTitle(state.uri.path), path: state.uri.toString()),
    routes: [
      GoRoute(path: '/chargement', builder: (_, _) => const _Splash()),
      GoRoute(path: '/bienvenue', builder: (_, _) => const WelcomePage()),
      GoRoute(path: '/connexion', builder: (_, state) => LoginPage(notice: state.extra as String?)),
      GoRoute(path: '/inscription', builder: (_, _) => const RegisterPage()),
      GoRoute(path: '/mot-de-passe-oublie', builder: (_, _) => const ForgotPasswordPage()),
      StatefulShellRoute.indexedStack(
        builder: (_, _, shell) => AppShell(shell: shell),
        branches: [
          StatefulShellBranch(routes: [GoRoute(path: '/', builder: (_, _) => const HomePage())]),
          StatefulShellBranch(routes: [GoRoute(path: '/emploi-du-temps', builder: (_, _) => const WeekPage())]),
          StatefulShellBranch(routes: [GoRoute(path: '/reseau', builder: (_, _) => const NetworkPage())]),
          StatefulShellBranch(routes: [GoRoute(path: '/ressources', builder: (_, _) => const ResourcesHomePage())]),
          StatefulShellBranch(routes: [GoRoute(path: '/menu', builder: (_, _) => const MenuPage())]),
        ],
      ),
      GoRoute(path: '/notifications', builder: (_, _) => const NotificationsPage()),
      GoRoute(path: '/moi', builder: (_, _) => const MePage()),
      GoRoute(path: '/verification', builder: (_, _) => const VerificationPage()),
      GoRoute(path: '/salles', builder: (_, _) => const RoomsPage()),
      GoRoute(path: '/salles/:key', builder: (_, state) => RoomPage(roomKey: state.pathParameters['key']!)),
      // Réseau, profils, publications
      GoRoute(path: '/reseau/publications/:id', builder: (_, s) => NetworkPostPage(id: s.pathParameters['id']!)),
      GoRoute(path: '/membres/:handle', builder: (_, s) => MemberPage(handle: s.pathParameters['handle']!)),
      GoRoute(path: '/profil', builder: (_, _) => const MyProfileRedirect()),
      GoRoute(path: '/publier/reseau', builder: (_, s) => NetworkComposerPage(editId: s.uri.queryParameters['modifier'])),
      GoRoute(
        path: '/publier/communaute/:id',
        builder: (_, s) => CommunityComposerPage(communityId: s.pathParameters['id']!, name: s.uri.queryParameters['nom'] ?? 'le club'),
      ),
      // Ressources (mêmes adresses que le site)
      GoRoute(
        path: '/ressources/matiere/:subject',
        builder: (_, s) => SubjectPage(
          subject: s.pathParameters['subject']!,
          program: s.uri.queryParameters['filiere'],
          level: int.tryParse(s.uri.queryParameters['niveau'] ?? ''),
          name: s.uri.queryParameters['nom'],
        ),
      ),
      GoRoute(
        path: '/ressources/deposer',
        builder: (_, s) => ResourceDepositPage(
          subject: s.uri.queryParameters['matiere'],
          program: s.uri.queryParameters['filiere'],
          level: int.tryParse(s.uri.queryParameters['niveau'] ?? ''),
        ),
      ),
      GoRoute(path: '/ressources/mes-depots', builder: (_, _) => const MyResourcesPage()),
      GoRoute(path: '/ressources/:id/modifier', builder: (_, s) => ResourceDepositPage(editId: s.pathParameters['id'])),
      GoRoute(path: '/ressources/:id', builder: (_, s) => ResourceDetailPage(id: s.pathParameters['id']!)),
      // Annonces, clubs et groupes
      GoRoute(path: '/annonces/nouvelle', builder: (_, _) => const AnnouncementComposePage()),
      GoRoute(path: '/annonces/mes-annonces', builder: (_, _) => const AnnouncementListPage(expired: false)),
      GoRoute(path: '/annonces/expirees', builder: (_, _) => const AnnouncementListPage(expired: true)),
      GoRoute(path: '/annonces/:id', builder: (_, s) => AnnouncementPage(id: s.pathParameters['id']!)),
      GoRoute(path: '/annonces/:id/modifier', builder: (_, s) => AnnouncementComposePage(editId: s.pathParameters['id'])),
      GoRoute(path: '/clubs', builder: (_, _) => const CommunitiesPage(groups: false)),
      GoRoute(path: '/groupes', builder: (_, _) => const CommunitiesPage(groups: true)),
      GoRoute(path: '/clubs/nouveau', builder: (_, _) => const CommunityFormPage(club: true)),
      GoRoute(path: '/groupes/nouveau', builder: (_, _) => const CommunityFormPage(club: false)),
      GoRoute(path: '/clubs/:slug/gerer', builder: (_, s) => CommunityManagePage(club: true, slug: s.pathParameters['slug']!)),
      GoRoute(path: '/groupes/:slug/gerer', builder: (_, s) => CommunityManagePage(club: false, slug: s.pathParameters['slug']!)),
      GoRoute(path: '/clubs/:slug', builder: (_, s) => CommunityDetailPage(club: true, slug: s.pathParameters['slug']!)),
      GoRoute(path: '/groupes/:slug', builder: (_, s) => CommunityDetailPage(club: false, slug: s.pathParameters['slug']!)),
      GoRoute(path: '/publications/:id', builder: (_, s) => CommunityPostPage(id: s.pathParameters['id']!)),
      // Cours, recherche, paramètres
      GoRoute(path: '/cours', builder: (_, _) => const CoursesPage()),
      GoRoute(path: '/cours/nouveau', builder: (_, _) => const CourseFormPage()),
      GoRoute(path: '/cours/a-rendre', builder: (_, _) => const ToDoPage()),
      GoRoute(path: '/cours/:id', builder: (_, s) => CoursePage(id: s.pathParameters['id']!, tab: s.uri.queryParameters['onglet'])),
      GoRoute(path: '/cours/:id/modifier', builder: (_, s) => CourseFormPage(editId: s.pathParameters['id'])),
      GoRoute(path: '/cours/:id/devoirs/nouveau', builder: (_, s) => AssignmentFormPage(courseId: s.pathParameters['id']!)),
      GoRoute(path: '/cours/:id/devoirs/:aid', builder: (_, s) => AssignmentPage(courseId: s.pathParameters['id']!, id: s.pathParameters['aid']!)),
      GoRoute(
        path: '/cours/:id/devoirs/:aid/modifier',
        builder: (_, s) => AssignmentFormPage(courseId: s.pathParameters['id']!, editId: s.pathParameters['aid']),
      ),
      GoRoute(path: '/recherche', builder: (_, _) => const SearchPage()),
      GoRoute(path: '/parametres', builder: (_, _) => const SettingsPage()),
      // Compte
      GoRoute(path: '/profil/modifier', builder: (_, _) => const ProfileEditPage()),
      GoRoute(path: '/classe', builder: (_, _) => const ChangeGroupPage()),
      GoRoute(path: '/mot-de-passe', builder: (_, _) => const ChangePasswordPage()),
      GoRoute(path: '/delegue', builder: (_, _) => const DelegatePage()),
      GoRoute(path: '/moderation', builder: (_, _) => const ModerationPage()),
      GoRoute(path: '/ressources/moderation', redirect: (_, _) => '/moderation'),
      // Anciennes adresses et liens reçus par e-mail (mêmes chemins que le site)
      GoRoute(path: '/accueil', redirect: (_, _) => '/'),
      GoRoute(path: '/emploi-du-temps/salles', redirect: (_, _) => '/salles'),
      GoRoute(path: '/notifications/:id', redirect: (_, _) => '/notifications'),
    ],
  );
});

class _Splash extends StatelessWidget {
  const _Splash();

  @override
  Widget build(BuildContext context) => const Scaffold(body: Center(child: FsmLogo(size: 72)));
}
