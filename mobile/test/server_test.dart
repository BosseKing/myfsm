import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/server.dart';

/// Adresse du serveur saisie dans l'appli (développement) : complétée et nettoyée, ou refusée.
void main() {
  test('adresse IP seule, avec ou sans schéma, barre finale retirée', () {
    expect(Server.normalize('192.168.1.20:3000'), 'http://192.168.1.20:3000');
    expect(Server.normalize('  http://192.168.1.20:3000/  '), 'http://192.168.1.20:3000');
    expect(Server.normalize('https://myfsm.tn/connexion?x=1'), 'https://myfsm.tn');
  });

  test('adresses inutilisables refusées', () {
    expect(Server.normalize(''), isNull);
    expect(Server.normalize('ftp://192.168.1.20'), isNull);
    expect(Server.normalize('http://'), isNull);
  });
}
