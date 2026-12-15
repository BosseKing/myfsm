// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_day_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableDayDto _$TimetableDayDtoFromJson(Map<String, dynamic> json) =>
    TimetableDayDto(
      date: DateTime.parse(json['date'] as String),
      dayOfWeek: (json['dayOfWeek'] as num).toInt(),
      inPeriod: json['inPeriod'] as bool,
      sessions: (json['sessions'] as List<dynamic>)
          .map((e) => TimetableSessionDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      closure: json['closure'] as String?,
    );

Map<String, dynamic> _$TimetableDayDtoToJson(TimetableDayDto instance) =>
    <String, dynamic>{
      'date': instance.date.toIso8601String(),
      'dayOfWeek': instance.dayOfWeek,
      'inPeriod': instance.inPeriod,
      'sessions': instance.sessions,
      'closure': instance.closure,
    };
