// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'week_pattern.dart';

part 'timetable_session_dto.g.dart';

/// Kind : CR, TD, TP ou null.<br />.///
/// Subgroup : Null : toute la classe ; sinon « Groupe 1 »…<br />.///
/// SharedWithClasses : Nombre de classes qui suivent cette séance ensemble (cours commun si &gt; 1).
@JsonSerializable()
class TimetableSessionDto {
  const TimetableSessionDto({
    required this.id,
    required this.start,
    required this.end,
    required this.startPeriod,
    required this.endPeriod,
    required this.subject,
    required this.kind,
    required this.teachers,
    required this.rooms,
    required this.subgroup,
    required this.sharedWithClasses,
    required this.weeks,
  });
  
  factory TimetableSessionDto.fromJson(Map<String, Object?> json) => _$TimetableSessionDtoFromJson(json);
  
  final String id;
  final String start;
  final String end;
  final int startPeriod;
  final int endPeriod;
  final String subject;
  final String? kind;
  final List<String> teachers;
  final List<String> rooms;
  final String? subgroup;
  final int sharedWithClasses;
  final WeekPattern weeks;

  Map<String, Object?> toJson() => _$TimetableSessionDtoToJson(this);
}
