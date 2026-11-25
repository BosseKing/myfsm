// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'timetable_period_dto.g.dart';

/// Start : Heure de début « HH:mm ».
@JsonSerializable()
class TimetablePeriodDto {
  const TimetablePeriodDto({
    required this.number,
    required this.start,
    required this.end,
  });
  
  factory TimetablePeriodDto.fromJson(Map<String, Object?> json) => _$TimetablePeriodDtoFromJson(json);
  
  final int number;
  final String start;
  final String end;

  Map<String, Object?> toJson() => _$TimetablePeriodDtoToJson(this);
}
