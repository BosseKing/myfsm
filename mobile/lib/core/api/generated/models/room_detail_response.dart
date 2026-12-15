// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_day_dto.dart';
import 'room_dto.dart';
import 'room_now_dto.dart';
import 'room_period_dto.dart';
import 'week_letter.dart';

part 'room_detail_response.g.dart';

/// Détail d'une salle : occupation de la semaine (même présentation que l'emploi du temps).
@JsonSerializable()
class RoomDetailResponse {
  const RoomDetailResponse({
    required this.room,
    required this.isFavorite,
    required this.syncedAt,
    required this.monday,
    required this.parity,
    required this.today,
    required this.periods,
    required this.days,
    required this.now,
  });
  
  factory RoomDetailResponse.fromJson(Map<String, Object?> json) => _$RoomDetailResponseFromJson(json);
  
  final RoomDto room;
  final bool isFavorite;
  final DateTime? syncedAt;
  final DateTime monday;
  final WeekLetter parity;
  final DateTime today;
  final List<RoomPeriodDto> periods;
  final List<RoomDayDto> days;
  final RoomNowDto now;

  Map<String, Object?> toJson() => _$RoomDetailResponseToJson(this);
}
