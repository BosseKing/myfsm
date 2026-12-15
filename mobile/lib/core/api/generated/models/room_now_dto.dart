// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_day_status.dart';
import 'room_period_dto.dart';

part 'room_now_dto.g.dart';

/// État de la salle maintenant (pour « En fait occupée »).
@JsonSerializable()
class RoomNowDto {
  const RoomNowDto({
    required this.status,
    required this.period,
    required this.freeNow,
    required this.reportCount,
    required this.reportedByMe,
    required this.canReport,
  });
  
  factory RoomNowDto.fromJson(Map<String, Object?> json) => _$RoomNowDtoFromJson(json);
  
  final RoomDayStatus status;
  final RoomPeriodDto? period;
  final bool freeNow;
  final int reportCount;
  final bool reportedByMe;
  final bool canReport;

  Map<String, Object?> toJson() => _$RoomNowDtoToJson(this);
}
