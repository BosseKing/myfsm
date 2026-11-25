// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_session_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableSessionDto _$TimetableSessionDtoFromJson(Map<String, dynamic> json) =>
    TimetableSessionDto(
      id: json['id'] as String,
      start: json['start'] as String,
      end: json['end'] as String,
      startPeriod: (json['startPeriod'] as num).toInt(),
      endPeriod: (json['endPeriod'] as num).toInt(),
      subject: json['subject'] as String,
      kind: json['kind'] as String?,
      teachers: (json['teachers'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      rooms: (json['rooms'] as List<dynamic>).map((e) => e as String).toList(),
      subgroup: json['subgroup'] as String?,
      sharedWithClasses: (json['sharedWithClasses'] as num).toInt(),
      weeks: WeekPattern.fromJson(json['weeks']),
    );

Map<String, dynamic> _$TimetableSessionDtoToJson(
  TimetableSessionDto instance,
) => <String, dynamic>{
  'id': instance.id,
  'start': instance.start,
  'end': instance.end,
  'startPeriod': instance.startPeriod,
  'endPeriod': instance.endPeriod,
  'subject': instance.subject,
  'kind': instance.kind,
  'teachers': instance.teachers,
  'rooms': instance.rooms,
  'subgroup': instance.subgroup,
  'sharedWithClasses': instance.sharedWithClasses,
  'weeks': instance.weeks,
};
