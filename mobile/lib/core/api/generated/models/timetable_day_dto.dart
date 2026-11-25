// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'timetable_session_dto.dart';

part 'timetable_day_dto.g.dart';

/// DayOfWeek : 1 = lundi … 6 = samedi.
@JsonSerializable()
class TimetableDayDto {
  const TimetableDayDto({
    required this.date,
    required this.dayOfWeek,
    required this.inPeriod,
    required this.sessions,
    this.closure,
  });
  
  factory TimetableDayDto.fromJson(Map<String, Object?> json) => _$TimetableDayDtoFromJson(json);
  
  final DateTime date;
  final int dayOfWeek;
  final bool inPeriod;
  final List<TimetableSessionDto> sessions;
  final String? closure;

  Map<String, Object?> toJson() => _$TimetableDayDtoToJson(this);
}
