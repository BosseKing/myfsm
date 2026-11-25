// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'auto_fetch_state.dart';

part 'timetable_auto_fetch_dto.g.dart';

/// Récupération automatique quand aucun emploi du temps n'existe. State : Idle (rien à faire), Retrying.///
/// (échecs, nouveaux essais), Stopped (24 h d'échecs : en attente de la synchro nocturne ou admin).///
/// Enabled : option EduPage:Sync:FetchWhenMissing. Syncing : essai en cours.
@JsonSerializable()
class TimetableAutoFetchDto {
  const TimetableAutoFetchDto({
    required this.enabled,
    required this.state,
    required this.syncing,
    required this.consecutiveFailures,
    required this.failingSince,
    required this.lastAttemptAt,
    required this.nextAttemptAt,
    required this.stoppedAt,
    required this.lastError,
  });
  
  factory TimetableAutoFetchDto.fromJson(Map<String, Object?> json) => _$TimetableAutoFetchDtoFromJson(json);
  
  final bool enabled;
  final AutoFetchState state;
  final bool syncing;
  final int consecutiveFailures;
  final DateTime? failingSince;
  final DateTime? lastAttemptAt;
  final DateTime? nextAttemptAt;
  final DateTime? stoppedAt;
  final String? lastError;

  Map<String, Object?> toJson() => _$TimetableAutoFetchDtoToJson(this);
}
