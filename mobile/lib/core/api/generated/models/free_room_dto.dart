// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_dto.dart';

part 'free_room_dto.g.dart';

/// FreeUntil : « HH:mm » : début du prochain cours dans la salle ; null : libre jusqu'à la fin de la journée.<br />.///
/// ReportCount : Signalements « en fait occupée » actifs pour ce créneau (3 : la salle est retirée de la liste).
@JsonSerializable()
class FreeRoomDto {
  const FreeRoomDto({
    required this.room,
    required this.freeUntil,
    required this.reportCount,
    required this.reportedByMe,
    required this.isFavorite,
  });
  
  factory FreeRoomDto.fromJson(Map<String, Object?> json) => _$FreeRoomDtoFromJson(json);
  
  final RoomDto room;
  final String? freeUntil;
  final int reportCount;
  final bool reportedByMe;
  final bool isFavorite;

  Map<String, Object?> toJson() => _$FreeRoomDtoToJson(this);
}
