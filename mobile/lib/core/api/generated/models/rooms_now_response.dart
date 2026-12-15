// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'favorite_room_dto.dart';
import 'free_room_dto.dart';
import 'room_day_status.dart';
import 'room_period_dto.dart';

part 'rooms_now_response.g.dart';

/// Salles libres en ce moment (heure de la faculté, Africa/Tunis).<br />.///
/// Period : Créneau de référence : en cours, ou le prochain après une courte pause (null hors des cours).<br />.///
/// SyncedAt : Dernière récupération de l'emploi du temps officiel.<br />.///
/// CanReport : Compte vérifié et créneau en cours : « En fait occupée » est possible.
@JsonSerializable()
class RoomsNowResponse {
  const RoomsNowResponse({
    required this.status,
    required this.date,
    required this.time,
    required this.period,
    required this.closureLabel,
    required this.syncedAt,
    required this.favorites,
    required this.rooms,
    required this.canReport,
  });
  
  factory RoomsNowResponse.fromJson(Map<String, Object?> json) => _$RoomsNowResponseFromJson(json);
  
  final RoomDayStatus status;
  final DateTime date;
  final String time;
  final RoomPeriodDto? period;
  final String? closureLabel;
  final DateTime? syncedAt;
  final List<FavoriteRoomDto> favorites;
  final List<FreeRoomDto> rooms;
  final bool canReport;

  Map<String, Object?> toJson() => _$RoomsNowResponseToJson(this);
}
