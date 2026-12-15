import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/date_symbol_data_local.dart';

import 'core/router.dart';
import 'core/server.dart';
import 'core/theme/app_theme.dart';
import 'core/theme/theme_mode.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting('fr_FR');
  try {
    await Server.load(); // adresse du serveur enregistrée (développement), avant tout appel réseau
  } catch (_) {
    // Réglage illisible : l'adresse de compilation reste utilisée, l'appli démarre quand même.
  }
  // Version publiée : un élément qui ne peut pas s'afficher laisse un message discret, pas un écran gris.
  if (kReleaseMode) {
    ErrorWidget.builder = (_) => const Center(
          child: Padding(padding: EdgeInsets.all(16), child: Text('Cet élément ne peut pas s\'afficher.', textAlign: TextAlign.center)),
        );
  }
  runApp(const ProviderScope(child: MyFsmApp()));
}

class MyFsmApp extends ConsumerWidget {
  const MyFsmApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => MaterialApp.router(
        title: 'myFsm',
        debugShowCheckedModeBanner: false,
        theme: buildTheme(Brightness.light),
        darkTheme: buildTheme(Brightness.dark),
        themeMode: ref.watch(themeModeProvider),
        routerConfig: ref.watch(routerProvider),
        locale: const Locale('fr'),
        supportedLocales: const [Locale('fr')],
        localizationsDelegates: GlobalMaterialLocalizations.delegates,
      );
}
