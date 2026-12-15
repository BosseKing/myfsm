import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:cookie_jar/cookie_jar.dart';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/api/api_client.dart';
import 'package:myfsm/core/api/api_error.dart';
import 'package:myfsm/core/upload.dart';

import 'session_refresh_test.dart' show authJson;

/// Serveur simulé : l'envoi répond 401 avec l'ancien jeton, puis reçoit le fichier en entier avec le nouveau.
class UploadServer implements HttpClientAdapter {
  final received = <String>[];
  int refreshCalls = 0;

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<Uint8List>? requestStream, Future<void>? cancelFuture) async {
    final body = requestStream == null ? '' : utf8.decode(await requestStream.expand((c) => c).toList(), allowMalformed: true);
    if (options.path == '/api/auth/refresh') {
      refreshCalls++;
      return ResponseBody.fromString(jsonEncode(authJson('neuf')), 200, headers: _json);
    }
    if (options.headers['Authorization'] != 'Bearer neuf') return ResponseBody.fromString('{}', 401, headers: _json);
    received.add(body);
    return ResponseBody.fromString('{"id":"img-1","url":"/media/posts/x/640.webp","width":640,"height":480}', 200, headers: _json);
  }

  static const _json = {Headers.contentTypeHeader: ['application/json']};

  @override
  void close({bool force = false}) {}
}

void main() {
  late Directory dir;
  setUp(() => dir = Directory.systemTemp.createTempSync('upload_test'));
  tearDown(() => dir.deleteSync(recursive: true));

  LocalFile file(String name, String content) {
    final f = File('${dir.path}/$name')..writeAsStringSync(content);
    return LocalFile(path: f.path, name: name, size: f.lengthSync());
  }

  test('jeton expiré pendant un envoi : session renouvelée, le fichier repart en entier', () async {
    final server = UploadServer();
    final container = ProviderContainer(overrides: [
      httpAdapterProvider.overrideWithValue(server),
      cookieJarProvider.overrideWithValue(CookieJar()),
    ]);
    addTearDown(container.dispose);
    container.read(tokenStoreProvider).token = 'expire';

    final json = await uploadFiles(container.read(dioProvider), '/api/network/posts/images', [file('photo.jpg', 'CONTENU-DE-LA-PHOTO')]);

    expect(json['id'], 'img-1');
    expect(server.refreshCalls, 1);
    expect(server.received.single, contains('CONTENU-DE-LA-PHOTO'));
    expect(server.received.single, contains('filename="photo.jpg"'));
  });

  test('plus de 20 Mo : refusé avant l\'envoi, avec le message du site', () async {
    final big = LocalFile(path: '${dir.path}/absent.pdf', name: 'cours.pdf', size: maxUploadBytes + 1);
    await expectLater(
      uploadFiles(Dio(), '/api/resources/files', [big], field: 'files'),
      throwsA(isA<ApiError>().having((e) => e.status, 'status', 413).having((e) => e.message, 'message', contains('20 Mo'))),
    );
  });

  test('type reconnu à l\'extension', () {
    expect(const LocalFile(path: 'x', name: 'Photo.JPG', size: 1).isImage, isTrue);
    expect(const LocalFile(path: 'x', name: 'cours.pdf', size: 1).isImage, isFalse);
    expect(const LocalFile(path: 'x', name: 'sans-extension', size: 1).extension, '');
  });
}
