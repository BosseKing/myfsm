// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_dto.dart';

part 'favorite_room_dto.g.dart';

/// Free : Libre maintenant (selon l'emploi du temps et les signalements).<br />.///
/// Until : « HH:mm » : libre jusqu'à (null : fin de journée) ou occupée jusqu'à.<br />.///
/// Subject : Cours en cours dans la salle, si elle est occupée.
@JsonSerializable()
class FavoriteRoomDto {
  const FavoriteRoomDto({
    required this.room,
    required this.free,
    required this.until,
    required this.subject,
  });
  
  factory FavoriteRoomDto.fromJson(Map<String, Object?> json) => _$FavoriteRoomDtoFromJson(json);
  
  final RoomDto room;
  final bool free;
  final String? until;
  final String? subject;

  Map<String, Object?> toJson() => _$FavoriteRoomDtoToJson(this);
}
