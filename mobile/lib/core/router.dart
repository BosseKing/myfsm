import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/auth/forgot_password_page.dart';
import '../features/auth/login_page.dart';
import '../features/auth/register_page.dart';
import '../features/auth/verification_page.dart';
import '../features/auth/welcome_page.dart';
import '../features/home/home_page.dart';
import '../features/me/me_page.dart';
import '../features/notifications/notifications_page.dart';
import '../features/rooms/rooms_pages.dart';
import '../features/shell/app_shell.dart';
import '../features/shell/later_page.dart';
import '../features/shell/menu_page.dart';
import '../features/timetable/week_page.dart';
import 'auth/session.dart';
import 'widgets/logo.dart';

const _public = {'/bienvenue', '/connexion', '/inscription', '/mot-de-passe-oublie'};

/// Titre de la page d'attente pour une page pas encore dans l'appli (mêmes chemins que le site).
String _laterTitle(String path) => switch (path) {
      _ when path.startsWith('/reseau') || path.startsWith('/membres') => 'Réseau',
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
          StatefulShellBranch(routes: [GoRoute(path: '/reseau', builder: (_, _) => const LaterPage(title: 'Réseau', path: '/reseau'))]),
          StatefulShellBranch(routes: [GoRoute(path: '/ressources', builder: (_, _) => const LaterPage(title: 'Ressources', path: '/ressources'))]),
          StatefulShellBranch(routes: [GoRoute(path: '/menu', builder: (_, _) => const MenuPage())]),
        ],
      ),
      GoRoute(path: '/notifications', builder: (_, _) => const NotificationsPage()),
      GoRoute(path: '/moi', builder: (_, _) => const MePage()),
      GoRoute(path: '/verification', builder: (_, _) => const VerificationPage()),
      GoRoute(path: '/salles', builder: (_, _) => const RoomsPage()),
      GoRoute(path: '/salles/:key', builder: (_, state) => RoomPage(roomKey: state.pathParameters['key']!)),
    ],
  );
});

class _Splash extends StatelessWidget {
  const _Splash();

  @override
  Widget build(BuildContext context) => const Scaffold(body: Center(child: FsmLogo(size: 72)));
}
