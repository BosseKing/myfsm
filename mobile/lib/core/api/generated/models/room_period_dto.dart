// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'room_period_dto.g.dart';

@JsonSerializable()
class RoomPeriodDto {
  const RoomPeriodDto({
    required this.number,
    required this.start,
    required this.end,
  });
  
  factory RoomPeriodDto.fromJson(Map<String, Object?> json) => _$RoomPeriodDtoFromJson(json);
  
  final int number;
  final String start;
  final String end;

  Map<String, Object?> toJson() => _$RoomPeriodDtoToJson(this);
}
