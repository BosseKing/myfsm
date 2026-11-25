import 'dart:convert';
import 'dart:typed_data';

import 'package:cookie_jar/cookie_jar.dart';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/api/api_client.dart';

Map<String, dynamic> authJson(String token) => {
      'accessToken': token,
      'accessTokenExpiresAt': '2026-11-25T12:15:00Z',
      'user': {
        'id': '01a00000-0000-7000-8000-000000000001',
        'firstName': 'Nour',
        'lastName': 'Ben Ali',
        'email': 'nour@example.com',
        'role': 'Etudiant',
        'status': 'Active',
        'isVerified': true,
        'mustReselectGroup': false,
        'canChangeGroup': true,
        'mustChangePassword': false,
        'hideFromSearch': false,
      },
    };

/// Serveur simulé : /api/feed répond 401 tant que le jeton n'est pas « neuf » ; /api/auth/refresh compte ses appels.
class FakeServer implements HttpClientAdapter {
  int refreshCalls = 0;
  bool refreshFails = false;

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<Uint8List>? requestStream, Future<void>? cancelFuture) async {
    await Future<void>.delayed(const Duration(milliseconds: 20));
    if (options.path == '/api/auth/refresh') {
      refreshCalls++;
      if (refreshFails) return ResponseBody.fromString('{}', 401, headers: _json);
      return ResponseBody.fromString(jsonEncode(authJson('neuf')), 200, headers: _json);
    }
    final ok = options.headers['Authorization'] == 'Bearer neuf';
    return ResponseBody.fromString(ok ? '{"ok":true}' : '{}', ok ? 200 : 401, headers: _json);
  }

  static const _json = {Headers.contentTypeHeader: ['application/json']};

  @override
  void close({bool force = false}) {}
}

void main() {
  late FakeServer server;
  late ProviderContainer container;

  setUp(() {
    server = FakeServer();
    container = ProviderContainer(overrides: [
      httpAdapterProvider.overrideWithValue(server),
      cookieJarProvider.overrideWithValue(CookieJar()),
    ]);
    container.read(tokenStoreProvider).token = 'expire';
  });

  tearDown(() => container.dispose());

  test('jeton expiré : un seul renouvellement pour plusieurs requêtes simultanées, puis nouvel essai', () async {
    final dio = container.read(dioProvider);
    final results = await Future.wait([for (var i = 0; i < 3; i++) dio.get<Map<String, dynamic>>('/api/feed')]);
    expect(results.map((r) => r.statusCode), everyElement(200));
    expect(server.refreshCalls, 1); // le jeton de session est à usage unique : jamais deux renouvellements en même temps
    expect(container.read(tokenStoreProvider).token, 'neuf');
  });

  test('renouvellement refusé : session terminée, la requête échoue avec 401', () async {
    server.refreshFails = true;
    var expired = false;
    container.read(tokenStoreProvider).onExpired = () => expired = true;
    final dio = container.read(dioProvider);
    await expectLater(dio.get<Map<String, dynamic>>('/api/feed'), throwsA(isA<DioException>().having((e) => e.response?.statusCode, 'status', 401)));
    expect(expired, isTrue);
    expect(container.read(tokenStoreProvider).token, isNull);
  });

  test('un 401 sur la connexion est une vraie réponse (pas de renouvellement)', () async {
    final dio = container.read(dioProvider);
    await expectLater(dio.post<Map<String, dynamic>>('/api/auth/login'), throwsA(isA<DioException>()));
    expect(server.refreshCalls, 0);
  });
}
