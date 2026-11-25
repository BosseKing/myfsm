// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'my_timetable_status.dart';
import 'timetable_day_dto.dart';
import 'timetable_group_dto.dart';
import 'timetable_info_dto.dart';
import 'timetable_period_dto.dart';
import 'timetable_week_dto.dart';

part 'my_timetable_response.g.dart';

/// Emploi du temps de la classe de l'utilisateur pour une semaine (lundi → samedi).
@JsonSerializable()
class MyTimetableResponse {
  const MyTimetableResponse({
    required this.status,
    required this.group,
    required this.timetable,
    required this.week,
    required this.periods,
    required this.days,
    this.syncInProgress = false,
    this.autoFetchStopped = false,
  });
  
  factory MyTimetableResponse.fromJson(Map<String, Object?> json) => _$MyTimetableResponseFromJson(json);
  
  final MyTimetableStatus status;
  final TimetableGroupDto? group;
  final TimetableInfoDto? timetable;
  final TimetableWeekDto? week;
  final List<TimetablePeriodDto> periods;
  final List<TimetableDayDto> days;
  final bool syncInProgress;
  final bool autoFetchStopped;

  Map<String, Object?> toJson() => _$MyTimetableResponseToJson(this);
}
