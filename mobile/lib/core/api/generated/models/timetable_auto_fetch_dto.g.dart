// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_auto_fetch_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableAutoFetchDto _$TimetableAutoFetchDtoFromJson(
  Map<String, dynamic> json,
) => TimetableAutoFetchDto(
  enabled: json['enabled'] as bool,
  state: AutoFetchState.fromJson(json['state']),
  syncing: json['syncing'] as bool,
  consecutiveFailures: (json['consecutiveFailures'] as num).toInt(),
  failingSince: json['failingSince'] == null
      ? null
      : DateTime.parse(json['failingSince'] as String),
  lastAttemptAt: json['lastAttemptAt'] == null
      ? null
      : DateTime.parse(json['lastAttemptAt'] as String),
  nextAttemptAt: json['nextAttemptAt'] == null
      ? null
      : DateTime.parse(json['nextAttemptAt'] as String),
  stoppedAt: json['stoppedAt'] == null
      ? null
      : DateTime.parse(json['stoppedAt'] as String),
  lastError: json['lastError'] as String?,
);

Map<String, dynamic> _$TimetableAutoFetchDtoToJson(
  TimetableAutoFetchDto instance,
) => <String, dynamic>{
  'enabled': instance.enabled,
  'state': instance.state,
  'syncing': instance.syncing,
  'consecutiveFailures': instance.consecutiveFailures,
  'failingSince': instance.failingSince?.toIso8601String(),
  'lastAttemptAt': instance.lastAttemptAt?.toIso8601String(),
  'nextAttemptAt': instance.nextAttemptAt?.toIso8601String(),
  'stoppedAt': instance.stoppedAt?.toIso8601String(),
  'lastError': instance.lastError,
};
