import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:myfsm/core/api/generated/export.dart';
import 'package:myfsm/core/auth/session.dart';
import 'package:myfsm/core/theme/app_theme.dart';
import 'package:myfsm/features/auth/group_picker.dart';
import 'package:myfsm/features/auth/login_page.dart';
import 'package:myfsm/features/auth/register_page.dart';

/// Session simulée : pas de serveur, enregistre les appels.
class FakeSession extends SessionNotifier {
  final logins = <(String, String)>[];
  RegisterRequest? registered;

  @override
  Session build() => const SessionAnonymous();

  @override
  Future<void> login(String email, String password) async => logins.add((email, password));

  @override
  Future<void> register(RegisterRequest request) async => registered = request;
}

GroupTreeResponse tree() => GroupTreeResponse.fromJson({
      'programs': [
        {
          'program': 'LEEA',
          'name': 'Électronique',
          'category': 'Licence',
          'levels': [
            {
              'level': 1,
              'tds': [
                {
                  'td': 1,
                  'section': null,
                  'tps': [
                    {'tp': 1, 'groupId': 'g-tp1', 'fullName': 'LEEA1TD1TP1', 'displayName': null},
                    {'tp': 2, 'groupId': 'g-tp2', 'fullName': 'LEEA1TD1TP2', 'displayName': null},
                  ],
                },
              ],
            },
          ],
        },
      ],
      'unclassified': [],
    });

Future<FakeSession> pump(WidgetTester tester, Widget page) async {
  final session = FakeSession();
  await tester.binding.setSurfaceSize(const Size(400, 900));
  await tester.pumpWidget(ProviderScope(
    overrides: [
      sessionProvider.overrideWith(() => session),
      groupTreeProvider.overrideWith((ref) async => tree()),
    ],
    child: MaterialApp(theme: buildTheme(Brightness.light), home: page),
  ));
  return session;
}

void main() {
  testWidgets('connexion : bouton jamais grisé, les champs manquants sont signalés', (tester) async {
    final session = await pump(tester, const LoginPage());
    await tester.tap(find.text('Se connecter'));
    await tester.pump();
    expect(find.text('Indiquez votre e-mail.'), findsOneWidget);
    expect(find.text('Indiquez votre mot de passe.'), findsOneWidget);
    expect(session.logins, isEmpty);

    await tester.enterText(find.widgetWithText(TextField, 'E-mail'), 'nour@gmail.com');
    await tester.enterText(find.widgetWithText(TextField, 'Mot de passe'), 'secret123');
    await tester.tap(find.text('Se connecter'));
    await tester.pump();
    expect(session.logins, [('nour@gmail.com', 'secret123')]);
  });

  testWidgets('connexion : le bouton œil affiche le mot de passe', (tester) async {
    await pump(tester, const LoginPage());
    await tester.enterText(find.widgetWithText(TextField, 'Mot de passe'), 'secret123');
    EditableText field() => tester.widget<EditableText>(find.descendant(of: find.widgetWithText(TextField, 'Mot de passe'), matching: find.byType(EditableText)));
    expect(field().obscureText, isTrue);
    await tester.tap(find.byTooltip('Afficher le mot de passe'));
    await tester.pump();
    expect(field().obscureText, isFalse);
  });

  testWidgets('inscription en 2 étapes : erreurs, adresse universitaire signalée tout de suite, classe, envoi', (tester) async {
    final session = await pump(tester, const RegisterPage());
    expect(find.text('Étape 1 sur 2 · Vos informations'), findsOneWidget);

    await tester.tap(find.text('Continuer'));
    await tester.pump();
    expect(find.text('Indiquez votre prénom.'), findsOneWidget);
    expect(find.text('8 caractères minimum.'), findsWidgets);

    await tester.enterText(find.widgetWithText(TextField, 'E-mail personnel'), 'nour@fsm.u-monastir.tn');
    await tester.pump();
    expect(find.textContaining('Utilisez une adresse personnelle'), findsOneWidget);

    await tester.enterText(find.widgetWithText(TextField, 'Prénom'), 'Nour');
    await tester.enterText(find.widgetWithText(TextField, 'Nom'), 'Ben Ali');
    await tester.enterText(find.widgetWithText(TextField, 'E-mail personnel'), 'nour.benali@gmail.com');
    await tester.enterText(find.widgetWithText(TextField, 'Mot de passe'), 'motdepasse1');
    await tester.tap(find.text('Continuer'));
    await tester.pumpAndSettle();
    expect(find.text('Étape 2 sur 2 · Votre classe'), findsOneWidget);

    await tester.tap(find.text('Créer mon compte').last);
    await tester.pump();
    expect(find.text('Choisissez votre classe.'), findsOneWidget);
    expect(session.registered, isNull);

    // Filière → (niveau et TD uniques : d'office) → TP.
    await tester.tap(find.text('Choisir…').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Électronique (LEEA)').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Choisir…').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('TP 2').last);
    await tester.pumpAndSettle();
    expect(find.text('LEEA1TD1TP2'), findsOneWidget);

    await tester.tap(find.text('Créer mon compte').last);
    await tester.pump();
    expect(session.registered?.groupId, 'g-tp2');
    expect(session.registered?.confirmPassword, 'motdepasse1');
    expect(session.registered?.email, 'nour.benali@gmail.com');
  });
}
