import 'dart:async';

import 'package:cookie_jar/cookie_jar.dart';
import 'package:dio/dio.dart';
import 'package:dio_cookie_manager/dio_cookie_manager.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../server.dart';
import '../storage/secure_cookie_storage.dart';
import 'api_error.dart';
import 'generated/export.dart';

/// Jeton d'accès (15 min) : en mémoire seulement. La session est recréée au lancement à partir du cookie
/// de session (stocké chiffré), comme le web au rechargement de la page.
class TokenStore {
  String? token;

  /// Appelé quand le renouvellement échoue (session terminée) : la session repasse en « déconnecté ».
  void Function()? onExpired;

  /// Appelé après un renouvellement réussi (nouvel utilisateur, ex. compte vérifié entre-temps).
  void Function(AuthResponse auth)? onRefreshed;
}

final tokenStoreProvider = Provider((ref) => TokenStore());

final cookieJarProvider = Provider<CookieJar>((ref) => PersistCookieJar(storage: SecureCookieStorage()));

/// Adaptateur HTTP (tests : réponses simulées ; null en production).
final httpAdapterProvider = Provider<HttpClientAdapter?>((ref) => null);

/// Routes où un 401 est une réponse normale (pas un jeton expiré).
const _noRefresh = {'/api/auth/login', '/api/auth/register', '/api/auth/refresh', '/api/auth/logout'};

final dioProvider = Provider<Dio>((ref) {
  final jar = ref.watch(cookieJarProvider);
  final tokens = ref.watch(tokenStoreProvider);
  final options = BaseOptions(
    // Adresse du serveur choisie dans l'appli (développement) : changer d'adresse recrée le client.
    baseUrl: ref.watch(serverUrlProvider),
    connectTimeout: const Duration(seconds: 15),
    receiveTimeout: const Duration(seconds: 30),
    headers: {'Accept': 'application/json'},
  );
  final adapter = ref.watch(httpAdapterProvider);
  final dio = Dio(options);
  // Dio séparé pour le renouvellement : même cookie, sans l'intercepteur (pas de boucle).
  final refreshDio = Dio(options)..interceptors.add(CookieManager(jar));
  if (adapter != null) {
    dio.httpClientAdapter = adapter;
    refreshDio.httpClientAdapter = adapter;
  }
  dio.interceptors
    ..add(CookieManager(jar))
    ..add(_AuthInterceptor(dio, refreshDio, tokens));
  return dio;
});

final apiProvider = Provider((ref) => FsmApi(ref.watch(dioProvider)));

class _AuthInterceptor extends QueuedInterceptor {
  _AuthInterceptor(this._dio, this._refreshDio, this._tokens);

  final Dio _dio;
  final Dio _refreshDio;
  final TokenStore _tokens;
  Future<bool>? _refreshing;

  @override
  void onRequest(RequestOptions options, RequestInterceptorHandler handler) {
    final token = _tokens.token;
    if (token != null) options.headers['Authorization'] = 'Bearer $token';
    handler.next(options);
  }

  @override
  Future<void> onError(DioException err, ErrorInterceptorHandler handler) async {
    final path = err.requestOptions.path;
    final retried = err.requestOptions.extra['retried'] == true;
    if (err.response?.statusCode != 401 || _noRefresh.contains(path) || _tokens.token == null || retried) {
      return handler.next(err);
    }
    // Requête partie avec un jeton déjà remplacé (une autre requête a renouvelé la session entre-temps) :
    // nouvel essai avec le jeton actuel, sans renouveler une seconde fois.
    final sentWith = err.requestOptions.headers['Authorization'];
    final alreadyRefreshed = sentWith != 'Bearer ${_tokens.token}';
    // Un seul renouvellement à la fois : le jeton de session est à usage unique (rotation).
    final ok = alreadyRefreshed || await (_refreshing ??= _refresh().whenComplete(() => _refreshing = null));
    if (!ok) return handler.next(err);
    try {
      final options = err.requestOptions
        ..headers['Authorization'] = 'Bearer ${_tokens.token}'
        ..extra['retried'] = true;
      // Un envoi de fichier (FormData) ne se relit qu'une fois : on en refait une copie pour le nouvel essai.
      final data = options.data;
      if (data is FormData) options.data = data.clone();
      handler.resolve(await _dio.fetch(options));
    } on DioException catch (e) {
      handler.next(e);
    } catch (e) {
      handler.next(DioException(requestOptions: err.requestOptions, error: e));
    }
  }

  Future<bool> _refresh() async {
    try {
      final response = await _refreshDio.post<Map<String, dynamic>>('/api/auth/refresh');
      final auth = AuthResponse.fromJson(response.data!);
      _tokens.token = auth.accessToken;
      _tokens.onRefreshed?.call(auth);
      return true;
    } catch (_) {
      _tokens.token = null;
      _tokens.onExpired?.call();
      return false;
    }
  }
}

/// Exécute un appel d'API et convertit les erreurs réseau / HTTP en [ApiError] (messages du web).
Future<T> guard<T>(Future<T> request) async {
  try {
    return await request;
  } on DioException catch (e) {
    final response = e.response;
    if (response == null) throw ApiError.network();
    throw ApiError.fromResponse(response.statusCode ?? 0, response.data);
  }
}
