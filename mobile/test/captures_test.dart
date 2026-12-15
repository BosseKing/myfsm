import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:myfsm/core/api/generated/export.dart';
import 'package:myfsm/core/auth/session.dart';
import 'package:myfsm/core/theme/app_theme.dart';
import 'package:myfsm/core/theme/theme_mode.dart';
import 'package:myfsm/features/auth/login_page.dart';
import 'package:myfsm/features/auth/register_page.dart';
import 'package:myfsm/features/auth/welcome_page.dart';
import 'package:myfsm/features/home/feed_cards.dart';
import 'package:myfsm/features/home/today_card.dart';
import 'package:myfsm/features/me/me_page.dart';
import 'package:myfsm/features/timetable/timetable_repository.dart';
import 'package:myfsm/features/timetable/week_page.dart';

import 'auth_forms_test.dart' show FakeSession;
import 'session_refresh_test.dart' show authJson;

/// Captures des écrans (revue de design), avec les vraies polices et des données d'exemple, format téléphone.
/// Lancement à la demande seulement :
///   flutter test test/captures_test.dart --update-goldens --dart-define=CAPTURES=true
/// Les images sont écrites dans test/captures/ (non versionnées).
const _enabled = bool.fromEnvironment('CAPTURES');

Future<void> _loadFonts() async {
  Future<void> family(String name, List<String> files) async {
    final loader = FontLoader(name);
    for (final f in files) {
      loader.addFont(rootBundle.load('assets/fonts/$f'));
    }
    await loader.load();
  }

  await family('Inter', ['Inter-Regular.ttf', 'Inter-Medium.ttf', 'Inter-SemiBold.ttf', 'Inter-Bold.ttf']);
  await family('BricolageGrotesque', ['BricolageGrotesque-SemiBold.ttf', 'BricolageGrotesque-Bold.ttf']);
  final flutterRoot = Platform.environment['FLUTTER_ROOT'] ?? 'C:/src/flutter';
  final icons = File('$flutterRoot/bin/cache/artifacts/material_fonts/materialicons-regular.otf');
  if (icons.existsSync()) {
    await (FontLoader('MaterialIcons')..addFont(Future.value(ByteData.sublistView(icons.readAsBytesSync())))).load();
  }
}

/// Semaine d'exemple : mercredi en cours (10:40, Monastir) avec 3 séances, comme la capture de l'accueil du site.
Map<String, dynamic> _week() {
  Map<String, dynamic> s(String id, String start, String end, int p1, int p2, String subject, String kind, String room, String teacher) => {
        'id': id, 'start': start, 'end': end, 'startPeriod': p1, 'endPeriod': p2, 'subject': subject, 'kind': kind,
        'teachers': [teacher], 'rooms': [room], 'subgroup': null, 'sharedWithClasses': 1, 'weeks': 'All',
      };
  final days = <Map<String, dynamic>>[];
  for (var i = 0; i < 6; i++) {
    final date = DateTime.utc(2026, 11, 23 + i).toIso8601String().substring(0, 10);
    days.add({
      'date': date,
      'dayOfWeek': i + 1,
      'inPeriod': true,
      'closure': null,
      'sessions': i == 2
          ? [
              s('a', '08:30', '11:45', 1, 2, 'Atelier électronique', 'TP', 'Électronique Numérique', 'MEFTEH.S'),
              s('b', '12:00', '13:30', 3, 3, 'Analyse 1', 'CR', 'A-6', 'H.EL KAMEL'),
              s('c', '13:45', '15:15', 4, 4, 'Algèbre 1', 'TD', '101', 'N.KERKENI'),
            ]
          : i == 5
              ? <Map<String, dynamic>>[]
              : [s('d$i', '08:30', '10:00', 1, 1, 'Systèmes d\'exploitation LINUX', 'CR', 'A-3', 'N.KERKENI')],
    });
  }
  return {
    'status': 'available',
    'group': {'id': 'g', 'fullName': 'LEEA1TD1TP1'},
    'timetable': null,
    'week': {'monday': '2026-11-23', 'parity': 'A', 'today': '2026-11-25'},
    'periods': [
      {'number': 1, 'start': '08:30', 'end': '10:00'},
      {'number': 2, 'start': '10:15', 'end': '11:45'},
      {'number': 3, 'start': '12:00', 'end': '13:30'},
      {'number': 4, 'start': '13:45', 'end': '15:15'},
      {'number': 5, 'start': '15:30', 'end': '17:00'},
    ],
    'days': days,
    'syncInProgress': false,
    'autoFetchStopped': false,
  };
}

class _AuthenticatedSession extends FakeSession {
  @override
  Session build() => SessionAuthenticated(AuthResponse.fromJson(authJson('x')).user);
}

class _FixedTheme extends ThemeModeNotifier {
  _FixedTheme(this.mode);
  final ThemeMode mode;
  @override
  ThemeMode build() => mode;
}

void main() {
  setUpAll(() async {
    await initializeDateFormatting('fr_FR');
    await _loadFonts();
  });

  Future<void> capture(WidgetTester tester, String name, Widget page, {Brightness brightness = Brightness.light}) async {
    tester.view.physicalSize = const Size(390 * 3, 844 * 3);
    tester.view.devicePixelRatio = 3;
    addTearDown(tester.view.reset);
    final timetable = TimetableResult(MyTimetableResponse.fromJson(_week()));
    await tester.pumpWidget(ProviderScope(
      overrides: [
        sessionProvider.overrideWith(_AuthenticatedSession.new),
        themeModeProvider.overrideWith(() => _FixedTheme(brightness == Brightness.dark ? ThemeMode.dark : ThemeMode.light)),
        timetableProvider.overrideWith((ref, week) async => timetable),
      ],
      child: MaterialApp(
        debugShowCheckedModeBanner: false,
        theme: buildTheme(brightness),
        home: page,
      ),
    ));
    await tester.pump(const Duration(milliseconds: 300));
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('captures/${brightness.name}-$name.png'));
  }

  final post = NetworkPost.fromJson({
    'id': 'p1',
    'author': {'userId': 'u', 'name': 'Rania Bouaziz', 'role': 'Etudiant', 'handle': 'rania', 'avatarUrl': null, 'classLabel': 'LEEA · 1re année'},
    'body': 'Premier prototype de notre **robot suiveur de ligne** qui fonctionne !\n- capteurs IR\n- Arduino Nano',
    'visibility': 'Fsm', 'images': [], 'video': null, 'likeCount': 12, 'likedByMe': false, 'commentCount': 3, 'commentsEnabled': true,
    'status': 'Visible', 'isMine': false, 'reportedByMe': false, 'createdAt': DateTime.now().subtract(const Duration(hours: 3)).toIso8601String(),
    'editedAt': null, 'isNew': true, 'resources': [],
  });

  testWidgets('captures', (tester) async {
    for (final b in Brightness.values) {
      await capture(tester, 'bienvenue', const WelcomePage(), brightness: b);
      await capture(tester, 'connexion', const LoginPage(), brightness: b);
      await capture(tester, 'inscription', const RegisterPage(), brightness: b);
      await capture(tester, 'emploi-du-temps', const WeekPage(), brightness: b);
      await capture(
        tester,
        'accueil',
        Scaffold(body: ListView(children: [const TodayCard(), const SizedBox(height: 8), NetworkPostCard(post)])),
        brightness: b,
      );
      await capture(tester, 'moi', const MePage(), brightness: b);
    }
  }, skip: !_enabled);
}
