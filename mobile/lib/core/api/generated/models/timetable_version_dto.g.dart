// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_version_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableVersionDto _$TimetableVersionDtoFromJson(Map<String, dynamic> json) =>
    TimetableVersionDto(
      id: json['id'] as String,
      edupageNumber: json['edupageNumber'] as String,
      label: json['label'] as String,
      validFrom: json['validFrom'] == null
          ? null
          : DateTime.parse(json['validFrom'] as String),
      validTo: json['validTo'] == null
          ? null
          : DateTime.parse(json['validTo'] as String),
      fetchedAt: DateTime.parse(json['fetchedAt'] as String),
      appliedAt: json['appliedAt'] == null
          ? null
          : DateTime.parse(json['appliedAt'] as String),
      forcedByAdmin: json['forcedByAdmin'] as bool,
      sessionCount: (json['sessionCount'] as num).toInt(),
      classCount: (json['classCount'] as num).toInt(),
      previousSessionCount: (json['previousSessionCount'] as num?)?.toInt(),
      rejectionReason: json['rejectionReason'] as String?,
      weekAnchor: DateTime.parse(json['weekAnchor'] as String),
      parityInverted: json['parityInverted'] as bool,
      currentWeekParity: WeekLetter.fromJson(json['currentWeekParity']),
    );

Map<String, dynamic> _$TimetableVersionDtoToJson(
  TimetableVersionDto instance,
) => <String, dynamic>{
  'id': instance.id,
  'edupageNumber': instance.edupageNumber,
  'label': instance.label,
  'validFrom': instance.validFrom?.toIso8601String(),
  'validTo': instance.validTo?.toIso8601String(),
  'fetchedAt': instance.fetchedAt.toIso8601String(),
  'appliedAt': instance.appliedAt?.toIso8601String(),
  'forcedByAdmin': instance.forcedByAdmin,
  'sessionCount': instance.sessionCount,
  'classCount': instance.classCount,
  'previousSessionCount': instance.previousSessionCount,
  'rejectionReason': instance.rejectionReason,
  'weekAnchor': instance.weekAnchor.toIso8601String(),
  'parityInverted': instance.parityInverted,
  'currentWeekParity': instance.currentWeekParity,
};
