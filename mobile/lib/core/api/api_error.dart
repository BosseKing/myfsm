/// Erreur renvoyée par l'API (format Problem Details, champ `code` stable). Mêmes messages que le web
/// (`web/src/api/errors.ts`), au vouvoiement.
class ApiError implements Exception {
  ApiError(this.message, this.status, this.code, this.fieldErrors);

  final String message;
  final int status;
  final String? code;
  final Map<String, List<String>> fieldErrors;

  factory ApiError.network() =>
      ApiError('Serveur injoignable. Vérifiez votre connexion et réessayez.', 0, 'network', const {});

  factory ApiError.fromResponse(int status, Object? body) {
    final problem = body is Map ? body : const {};
    final code = problem['code'] is String ? problem['code'] as String : null;
    final detail = problem['detail'] is String ? problem['detail'] as String : null;
    final errors = <String, List<String>>{};
    final raw = problem['errors'];
    if (raw is Map) {
      raw.forEach((k, v) {
        if (v is List) errors['$k'] = v.map((e) => '$e').toList();
      });
    }
    return ApiError(detail ?? _fallback(status, code), status, code, errors);
  }

  /// Messages de validation à plat, sinon le message principal.
  List<String> get messages {
    final details = fieldErrors.values.expand((e) => e).toList();
    return details.isNotEmpty ? details : [message];
  }

  bool get isForbidden => status == 403;
  bool get isNotFound => status == 404;

  @override
  String toString() => message;
}

String _fallback(int status, String? code) {
  if (code == 'validation_failed') return 'Certains champs sont invalides.';
  if (code == 'rate_limited') return 'Trop de requêtes. Réessayez dans quelques instants.';
  return switch (status) {
    401 => 'Votre session a expiré. Reconnectez-vous.',
    403 => "Vous n'avez pas accès à cette action.",
    404 => 'Élément introuvable.',
    429 => 'Trop de tentatives. Réessayez plus tard.',
    _ => status >= 500 ? 'Erreur du serveur. Réessayez plus tard.' : 'La requête a échoué.',
  };
}

/// Messages à afficher pour une erreur quelconque (une chaîne est affichée telle quelle).
List<String> errorMessages(Object? error) => switch (error) {
      ApiError e => e.messages,
      String s => [s],
      _ => ['Erreur inattendue.'],
    };
