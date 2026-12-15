// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_info_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableInfoDto _$TimetableInfoDtoFromJson(Map<String, dynamic> json) =>
    TimetableInfoDto(
      label: json['label'] as String,
      validFrom: json['validFrom'] == null
          ? null
          : DateTime.parse(json['validFrom'] as String),
      validTo: json['validTo'] == null
          ? null
          : DateTime.parse(json['validTo'] as String),
      syncedAt: DateTime.parse(json['syncedAt'] as String),
      firstWeek: DateTime.parse(json['firstWeek'] as String),
      lastWeek: json['lastWeek'] == null
          ? null
          : DateTime.parse(json['lastWeek'] as String),
    );

Map<String, dynamic> _$TimetableInfoDtoToJson(TimetableInfoDto instance) =>
    <String, dynamic>{
      'label': instance.label,
      'validFrom': instance.validFrom?.toIso8601String(),
      'validTo': instance.validTo?.toIso8601String(),
      'syncedAt': instance.syncedAt.toIso8601String(),
      'firstWeek': instance.firstWeek.toIso8601String(),
      'lastWeek': instance.lastWeek?.toIso8601String(),
    };
