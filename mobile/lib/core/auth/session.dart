import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../api/api_client.dart';
import '../api/generated/export.dart';
import '../server.dart';

sealed class Session {
  const Session();
}

final class SessionLoading extends Session {
  const SessionLoading();
}

final class SessionAnonymous extends Session {
  const SessionAnonymous();
}

final class SessionAuthenticated extends Session {
  const SessionAuthenticated(this.user);
  final CurrentUserResponse user;
}

extension CurrentUserX on CurrentUserResponse {
  bool get isStudent => role == UserRole.etudiant || role == UserRole.delegue;
  bool get isTeacher => role == UserRole.enseignant;
  String get fullName => '$firstName $lastName';

  /// Compte limité : étudiant pas encore vérifié par l'adresse universitaire.
  bool get isLimited => isStudent && !isVerified;
}

/// Session de l'appli. Au lancement : renouvellement à partir du cookie de session (connecté si possible).
class SessionNotifier extends Notifier<Session> {
  @override
  Session build() {
    // Nouvelle adresse de serveur (développement) : la session repart de zéro et se restaure auprès de lui.
    ref.watch(serverUrlProvider);
    final tokens = ref.read(tokenStoreProvider)..token = null;
    tokens.onExpired = () => state = const SessionAnonymous();
    tokens.onRefreshed = (auth) => state = SessionAuthenticated(auth.user);
    Future.microtask(_restore);
    return const SessionLoading();
  }

  FsmApi get _api => ref.read(apiProvider);

  Future<void> _restore() async {
    try {
      apply(await guard(_api.auth.refreshToken()));
    } catch (_) {
      ref.read(tokenStoreProvider).token = null;
      state = const SessionAnonymous();
    }
  }

  void apply(AuthResponse auth) {
    ref.read(tokenStoreProvider).token = auth.accessToken;
    state = SessionAuthenticated(auth.user);
  }

  Future<void> login(String email, String password) async =>
      apply(await guard(_api.auth.login(body: LoginRequest(email: email.trim(), password: password))));

  Future<void> register(RegisterRequest request) async => apply(await guard(_api.auth.register(body: request)));

  /// Recharge l'utilisateur (ex. après la vérification de l'adresse universitaire).
  Future<void> reloadUser() async {
    final user = await guard(_api.auth.getCurrentUser());
    state = SessionAuthenticated(user);
  }

  Future<void> logout() async {
    try {
      await guard(_api.auth.logout());
    } catch (_) {
      // Hors ligne : la session locale est effacée quand même.
    }
    ref.read(tokenStoreProvider).token = null;
    await ref.read(cookieJarProvider).deleteAll();
    state = const SessionAnonymous();
  }
}

final sessionProvider = NotifierProvider<SessionNotifier, Session>(SessionNotifier.new);

CurrentUserResponse? _lastUser;

/// Utilisateur connecté (à utiliser sous une route protégée). Pendant une déconnexion, les écrans protégés se
/// reconstruisent une dernière fois avant d'être quittés : on leur rend le dernier utilisateur connu au lieu
/// de faire planter l'affichage.
final currentUserProvider = Provider<CurrentUserResponse>((ref) {
  final session = ref.watch(sessionProvider);
  if (session is SessionAuthenticated) return _lastUser = session.user;
  return _lastUser ?? (throw StateError('Aucun utilisateur connecté.'));
});
