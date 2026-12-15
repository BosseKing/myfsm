import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:myfsm/core/time.dart';

void main() {
  setUpAll(() => initializeDateFormatting('fr_FR'));

  test("heure de Monastir (UTC+1) quel que soit le fuseau du téléphone", () {
    final n = nowInTunis(DateTime.utc(2026, 11, 24, 23, 30)); // 00:30 le 25 à Monastir
    expect(n.date, DateTime.utc(2026, 11, 25));
    expect(n.minutes, 30);
  });

  test('durées : « 25 min », « 1 h », « 1 h 05 »', () {
    expect(formatDelay(25), '25 min');
    expect(formatDelay(60), '1 h');
    expect(formatDelay(65), '1 h 05');
  });

  test('dates relatives des publications (comme le web)', () {
    final now = DateTime(2026, 11, 25, 12);
    expect(formatRelative(now.subtract(const Duration(seconds: 20)), now), "à l'instant");
    expect(formatRelative(now.subtract(const Duration(minutes: 5)), now), 'il y a 5 minutes');
    expect(formatRelative(now.subtract(const Duration(hours: 3)), now), 'il y a 3 heures');
    expect(formatRelative(now.subtract(const Duration(hours: 30)), now), 'hier');
    expect(formatRelative(DateTime(2026, 11, 2), now), '2 nov.');
  });

  test('jours en français', () {
    expect(formatLongDay(DateTime.utc(2026, 11, 25)), 'Mercredi 25 novembre');
    expect(formatWeekday(DateTime.utc(2026, 11, 25)), 'Mer');
    expect(toMinutes('08:30'), 510);
  });
}
