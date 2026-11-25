/// Configuration de compilation (`--dart-define`). Aucun secret ici : seulement des adresses publiques.
///
/// Développement sur un téléphone branché au PC (même Wi-Fi) :
///   flutter run --dart-define=API_BASE_URL=http://192.168.1.20:3000
/// (adresse IP du PC ; le port 3000 est celui du site, qui relaie /api vers le serveur).
library;

import 'server.dart';

/// Adresse de compilation ; en développement, l'appli peut en utiliser une autre (voir [Server]).
const apiBaseUrl = String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:3000');

/// Adresse du site (ouvrir une page qui n'existe pas encore dans l'appli) ; vide : même adresse que le serveur.
const _webBaseUrl = String.fromEnvironment('WEB_BASE_URL');

/// Adresse d'une image ou d'un fichier renvoyée par l'API, utilisable depuis le téléphone :
/// - chemin relatif (« /api/… ») → préfixé par l'adresse du serveur ;
/// - en développement, le stockage local répond sur « localhost », inaccessible depuis le téléphone :
///   l'hôte est remplacé par celui du serveur (même machine), le port est conservé.
String? mediaUrl(String? url) {
  if (url == null || url.isEmpty) return null;
  final uri = Uri.tryParse(url);
  if (uri == null) return null;
  final base = Uri.parse(Server.current);
  if (!uri.hasScheme) return base.resolveUri(uri).toString();
  if (uri.host == 'localhost' || uri.host == '127.0.0.1') return uri.replace(host: base.host).toString();
  return url;
}

/// Lien vers la même page sur le site.
Uri webUrl(String path) => Uri.parse(_webBaseUrl.isEmpty ? Server.current : _webBaseUrl).resolve(path);
