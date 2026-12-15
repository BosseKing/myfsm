import 'package:intl/intl.dart';

/// Heure de la faculté (Monastir, UTC+1 toute l'année, sans heure d'été), quel que soit le fuseau du téléphone.
({DateTime date, int minutes}) nowInTunis([DateTime? at]) {
  final t = (at ?? DateTime.now()).toUtc().add(const Duration(hours: 1));
  return (date: DateTime.utc(t.year, t.month, t.day), minutes: t.hour * 60 + t.minute);
}

/// Jour calendaire (sans heure ni fuseau) d'une date de l'API (« AAAA-MM-JJ »).
DateTime dayOf(DateTime d) => DateTime.utc(d.year, d.month, d.day);

bool sameDay(DateTime a, DateTime b) => a.year == b.year && a.month == b.month && a.day == b.day;

int toMinutes(String hhmm) {
  final parts = hhmm.split(':');
  return (int.tryParse(parts.first) ?? 0) * 60 + (parts.length > 1 ? int.tryParse(parts[1]) ?? 0 : 0);
}

String _cap(String s) => s.isEmpty ? s : s[0].toUpperCase() + s.substring(1);

/// « Mercredi 25 novembre ».
String formatLongDay(DateTime d) => _cap(DateFormat('EEEE d MMMM', 'fr_FR').format(d));

/// « Mer ».
String formatWeekday(DateTime d) => _cap(DateFormat('EEE', 'fr_FR').format(d).replaceAll('.', ''));

/// « 23 nov. – 28 nov. » (lundi au samedi).
String formatWeekRange(DateTime monday) {
  final f = DateFormat('d MMM', 'fr_FR');
  return '${f.format(monday)} – ${f.format(monday.add(const Duration(days: 5)))}';
}

/// « 25 nov. 2026 à 10:42 ».
/// « 12 décembre 2026 » (vide si aucune date).
String formatDate(DateTime? d) => d == null ? '' : DateFormat('d MMMM y', 'fr_FR').format(d.toLocal());

String formatDateTime(DateTime d) => DateFormat("d MMM y 'à' HH:mm", 'fr_FR').format(d.toLocal());

/// « dans 1 h 05 », « 25 min ».
String formatDelay(int minutes) {
  if (minutes < 60) return '$minutes min';
  final h = minutes ~/ 60, m = minutes % 60;
  return m == 0 ? '$h h' : '$h h ${m.toString().padLeft(2, '0')}';
}

/// Date relative des publications, comme le web : « à l'instant », « il y a 5 minutes », « il y a 3 heures »,
/// « hier », puis « 22 nov. ».
String formatRelative(DateTime at, [DateTime? now]) {
  final n = now ?? DateTime.now();
  final minutes = (n.difference(at.toLocal()).inSeconds / 60).round();
  if (minutes < 1) return "à l'instant";
  if (minutes < 60) return 'il y a $minutes minute${minutes > 1 ? 's' : ''}';
  final hours = (minutes / 60).round();
  if (hours < 24) return 'il y a $hours heure${hours > 1 ? 's' : ''}';
  if (hours < 48) return 'hier';
  final local = at.toLocal();
  return DateFormat(local.year == n.year ? 'd MMM' : 'd MMM y', 'fr_FR').format(local);
}
