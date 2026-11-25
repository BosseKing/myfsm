import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'config.dart';

/// Adresse du serveur myFsm utilisée par l'appli.
///
/// Développement : modifiable dans l'appli (le téléphone ne peut pas joindre « localhost » : il faut l'adresse
/// IP du PC, ex. http://192.168.1.20:3000), gardée sur le téléphone. Version publiée : toujours l'adresse
/// de compilation (API_BASE_URL), le réglage n'apparaît pas.
abstract final class Server {
  static const _key = 'server_url';

  /// Le réglage est proposé seulement hors version publiée.
  static const editable = !kReleaseMode;

  /// Adresse courante (lue par les fonctions sans Riverpod, ex. [mediaUrl]).
  static String current = apiBaseUrl;

  /// Lit l'adresse enregistrée avant le lancement de l'appli (aucun appel réseau avec une mauvaise adresse).
  static Future<String> load() async {
    if (!editable) return current = apiBaseUrl;
    final saved = (await SharedPreferences.getInstance()).getString(_key);
    return current = saved ?? apiBaseUrl;
  }

  /// « 192.168.1.20:3000 » → « http://192.168.1.20:3000 » ; null si l'adresse n'est pas utilisable.
  static String? normalize(String input) {
    var text = input.trim();
    if (text.isEmpty) return null;
    if (!text.contains('://')) text = 'http://$text';
    final uri = Uri.tryParse(text);
    if (uri == null || uri.host.isEmpty || (uri.scheme != 'http' && uri.scheme != 'https')) return null;
    return '${uri.scheme}://${uri.authority}'; // schéma, hôte et port seulement
  }
}

class ServerUrlNotifier extends Notifier<String> {
  @override
  String build() => Server.current;

  Future<void> set(String url) async {
    Server.current = url;
    state = url;
    await (await SharedPreferences.getInstance()).setString(Server._key, url);
  }

  /// Revient à l'adresse de compilation.
  Future<void> reset() async {
    Server.current = apiBaseUrl;
    state = apiBaseUrl;
    await (await SharedPreferences.getInstance()).remove(Server._key);
  }
}

final serverUrlProvider = NotifierProvider<ServerUrlNotifier, String>(ServerUrlNotifier.new);
