// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'week_pattern.dart';

part 'room_session_dto.g.dart';

/// Séance dans une salle (Classes : noms des classes qui la suivent).
@JsonSerializable()
class RoomSessionDto {
  const RoomSessionDto({
    required this.start,
    required this.end,
    required this.startPeriod,
    required this.endPeriod,
    required this.subject,
    required this.kind,
    required this.teachers,
    required this.classes,
    required this.weeks,
  });
  
  factory RoomSessionDto.fromJson(Map<String, Object?> json) => _$RoomSessionDtoFromJson(json);
  
  final String start;
  final String end;
  final int startPeriod;
  final int endPeriod;
  final String subject;
  final String? kind;
  final List<String> teachers;
  final List<String> classes;
  final WeekPattern weeks;

  Map<String, Object?> toJson() => _$RoomSessionDtoToJson(this);
}
