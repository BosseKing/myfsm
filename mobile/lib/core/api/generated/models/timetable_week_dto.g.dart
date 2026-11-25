// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'timetable_week_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TimetableWeekDto _$TimetableWeekDtoFromJson(Map<String, dynamic> json) =>
    TimetableWeekDto(
      monday: DateTime.parse(json['monday'] as String),
      parity: WeekLetter.fromJson(json['parity']),
      today: DateTime.parse(json['today'] as String),
    );

Map<String, dynamic> _$TimetableWeekDtoToJson(TimetableWeekDto instance) =>
    <String, dynamic>{
      'monday': instance.monday.toIso8601String(),
      'parity': instance.parity,
      'today': instance.today.toIso8601String(),
    };
