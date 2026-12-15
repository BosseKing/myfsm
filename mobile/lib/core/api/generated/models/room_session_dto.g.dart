// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'room_session_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RoomSessionDto _$RoomSessionDtoFromJson(Map<String, dynamic> json) =>
    RoomSessionDto(
      start: json['start'] as String,
      end: json['end'] as String,
      startPeriod: (json['startPeriod'] as num).toInt(),
      endPeriod: (json['endPeriod'] as num).toInt(),
      subject: json['subject'] as String,
      kind: json['kind'] as String?,
      teachers: (json['teachers'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      classes: (json['classes'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      weeks: WeekPattern.fromJson(json['weeks']),
    );

Map<String, dynamic> _$RoomSessionDtoToJson(RoomSessionDto instance) =>
    <String, dynamic>{
      'start': instance.start,
      'end': instance.end,
      'startPeriod': instance.startPeriod,
      'endPeriod': instance.endPeriod,
      'subject': instance.subject,
      'kind': instance.kind,
      'teachers': instance.teachers,
      'classes': instance.classes,
      'weeks': instance.weeks,
    };
