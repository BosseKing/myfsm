// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'free_room_dto.dart';
import 'room_day_status.dart';
import 'room_period_dto.dart';

part 'rooms_search_response.g.dart';

/// Salles libres pendant tous les créneaux demandés.
@JsonSerializable()
class RoomsSearchResponse {
  const RoomsSearchResponse({
    required this.status,
    required this.date,
    required this.periods,
    required this.closureLabel,
    required this.syncedAt,
    required this.rooms,
  });
  
  factory RoomsSearchResponse.fromJson(Map<String, Object?> json) => _$RoomsSearchResponseFromJson(json);
  
  final RoomDayStatus status;
  final DateTime date;
  final List<RoomPeriodDto> periods;
  final String? closureLabel;
  final DateTime? syncedAt;
  final List<FreeRoomDto> rooms;

  Map<String, Object?> toJson() => _$RoomsSearchResponseToJson(this);
}
