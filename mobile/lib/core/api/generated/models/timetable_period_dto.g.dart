// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_period_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetablePeriodDto _$TimetablePeriodDtoFromJson(Map<String, dynamic> json) =>
    TimetablePeriodDto(
      number: (json['number'] as num).toInt(),
      start: json['start'] as String,
      end: json['end'] as String,
    );

Map<String, dynamic> _$TimetablePeriodDtoToJson(TimetablePeriodDto instance) =>
    <String, dynamic>{
      'number': instance.number,
      'start': instance.start,
      'end': instance.end,
    };
