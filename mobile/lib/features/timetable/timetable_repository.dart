import 'dart:async';
import 'dart:convert';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_error.dart';
import '../../core/api/generated/export.dart';

/// Emploi du temps d'une semaine. [cachedAt] non nul : données lues sur le téléphone (hors connexion),
/// enregistrées à cette date — l'écran affiche « Mis à jour le … ».
class TimetableResult {
  const TimetableResult(this.data, {this.cachedAt});
  final MyTimetableResponse data;
  final DateTime? cachedAt;
}

String weekParam(DateTime monday) => DateFormat('yyyy-MM-dd').format(monday);

/// Semaine contenant [week] (AAAA-MM-JJ), ou la semaine en cours si null. Chaque réponse est gardée sur le
/// téléphone ; sans réseau, la dernière version enregistrée est affichée.
final timetableProvider = FutureProvider.autoDispose.family<TimetableResult, String?>((ref, week) async {
  final dio = ref.read(dioProvider);
  final key = 'timetable.${week ?? 'current'}';
  final prefs = await SharedPreferences.getInstance();
  try {
    final response = await guard(dio.get<Map<String, dynamic>>('/api/timetable/me', queryParameters: week == null ? null : {'week': week}));
    final json = response.data!;
    final data = MyTimetableResponse.fromJson(json);
    if (data.status == MyTimetableStatus.available) {
      await prefs.setString(key, jsonEncode({'savedAt': DateTime.now().toIso8601String(), 'data': json}));
    }
    // Pas encore d'emploi du temps : le serveur le récupère tout de suite ; l'écran se met à jour seul.
    if (data.status == MyTimetableStatus.notSynced) {
      final timer = Timer(const Duration(seconds: 4), ref.invalidateSelf);
      ref.onDispose(timer.cancel);
    }
    return TimetableResult(data);
  } on ApiError catch (e) {
    if (e.code != 'network') rethrow;
    final saved = prefs.getString(key);
    if (saved == null) rethrow;
    final cached = jsonDecode(saved) as Map<String, dynamic>;
    return TimetableResult(
      MyTimetableResponse.fromJson(cached['data'] as Map<String, dynamic>),
      cachedAt: DateTime.parse(cached['savedAt'] as String),
    );
  }
});
