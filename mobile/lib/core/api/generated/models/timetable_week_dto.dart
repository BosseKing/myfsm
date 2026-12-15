// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'week_letter.dart';

part 'timetable_week_dto.g.dart';

/// Monday : Lundi de la semaine affichée.<br />.///
/// Today : Date du jour (fuseau de la faculté).
@JsonSerializable()
class TimetableWeekDto {
  const TimetableWeekDto({
    required this.monday,
    required this.parity,
    required this.today,
  });
  
  factory TimetableWeekDto.fromJson(Map<String, Object?> json) => _$TimetableWeekDtoFromJson(json);
  
  final DateTime monday;
  final WeekLetter parity;
  final DateTime today;

  Map<String, Object?> toJson() => _$TimetableWeekDtoToJson(this);
}
