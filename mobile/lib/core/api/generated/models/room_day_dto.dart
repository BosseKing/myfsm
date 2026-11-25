// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_session_dto.dart';

part 'room_day_dto.g.dart';

@JsonSerializable()
class RoomDayDto {
  const RoomDayDto({
    required this.date,
    required this.dayOfWeek,
    required this.inPeriod,
    required this.closure,
    required this.sessions,
  });
  
  factory RoomDayDto.fromJson(Map<String, Object?> json) => _$RoomDayDtoFromJson(json);
  
  final DateTime date;
  final int dayOfWeek;
  final bool inPeriod;
  final String? closure;
  final List<RoomSessionDto> sessions;

  Map<String, Object?> toJson() => _$RoomDayDtoToJson(this);
}
