import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/api/api_error.dart';

void main() {
  test('détail du serveur, ou message de repli selon le statut (comme le web)', () {
    expect(ApiError.fromResponse(400, {'code': 'x', 'detail': 'Adresse déjà utilisée.'}).message, 'Adresse déjà utilisée.');
    expect(ApiError.fromResponse(429, null).message, 'Trop de tentatives. Réessayez plus tard.');
    expect(ApiError.fromResponse(503, 'html').message, 'Erreur du serveur. Réessayez plus tard.');
    expect(ApiError.fromResponse(400, {'code': 'validation_failed'}).message, 'Certains champs sont invalides.');
  });

  test('erreurs de validation à plat', () {
    final e = ApiError.fromResponse(400, {
      'code': 'validation_failed',
      'errors': {'Password': ['Le mot de passe doit contenir au moins 8 caractères.'], 'Email': ['E-mail invalide.']},
    });
    expect(errorMessages(e), ['Le mot de passe doit contenir au moins 8 caractères.', 'E-mail invalide.']);
  });

  test('réseau injoignable et texte simple', () {
    expect(errorMessages(ApiError.network()), ['Serveur injoignable. Vérifiez votre connexion et réessayez.']);
    expect(errorMessages('Trop de tentatives.'), ['Trop de tentatives.']);
  });
}
