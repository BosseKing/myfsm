import 'dart:async';

import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../api/api_client.dart';
import '../auth/session.dart';
import '../config.dart';
import '../server.dart';

/// En-têtes des images servies par `/media/…` (photos de profil, bannières, images des publications).
///
/// Comme le site, l'appli ouvre une « session média » (cookie HttpOnly limité à /media, 24 h) ; le navigateur
/// le renvoie seul, l'appli doit le joindre à chaque image. Renouvelé toutes les 12 h et à chaque connexion.
final mediaHeadersProvider = FutureProvider<Map<String, String>>((ref) async {
  final userId = ref.watch(sessionProvider.select((s) => s is SessionAuthenticated ? s.user.id : null));
  final server = ref.watch(serverUrlProvider);
  if (userId == null) return const {};
  await guard(ref.read(apiProvider).network.openMediaSession());
  final cookies = await ref.read(cookieJarProvider).loadForRequest(Uri.parse(server).resolve('/media/'));
  final timer = Timer(const Duration(hours: 12), ref.invalidateSelf);
  ref.onDispose(timer.cancel);
  return cookies.isEmpty ? const {} : {'Cookie': cookies.map((c) => '${c.name}=${c.value}').join('; ')};
});

/// Image renvoyée par l'API (chemin relatif ou adresse complète), avec la session média si besoin.
class MediaImage extends ConsumerWidget {
  const MediaImage(this.url, {super.key, this.width, this.height, this.fit = BoxFit.cover, this.placeholder});
  final String url;
  final double? width, height;
  final BoxFit fit;
  final Widget? placeholder;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final src = mediaUrl(url);
    if (src == null) return SizedBox(width: width, height: height);
    // Seules les images de /media ont besoin du cookie ; les liens signés du stockage se suffisent.
    final needsSession = Uri.parse(src).path.startsWith('/media/');
    final headers = needsSession ? ref.watch(mediaHeadersProvider).value : const <String, String>{};
    if (headers == null) return placeholder ?? SizedBox(width: width, height: height);
    return CachedNetworkImage(
      imageUrl: src,
      httpHeaders: headers,
      width: width,
      height: height,
      fit: fit,
      placeholder: placeholder == null ? null : (_, _) => placeholder!,
      errorWidget: (_, _, _) => SizedBox(width: width, height: height),
    );
  }
}
