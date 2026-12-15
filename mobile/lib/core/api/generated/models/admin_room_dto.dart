// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_type.dart';

part 'admin_room_dto.g.dart';

/// Fiche complète : valeurs déduites (Auto…) et corrections de l'admin (null : valeur déduite).
@JsonSerializable()
class AdminRoomDto {
  const AdminRoomDto({
    required this.key,
    required this.name,
    required this.edupageId,
    required this.autoBuilding,
    required this.autoType,
    required this.autoFloor,
    required this.building,
    required this.type,
    required this.floor,
    required this.capacity,
    required this.hidden,
    required this.adminUpdatedAt,
    required this.adminUpdatedBy,
    required this.sessionsPerWeek,
    required this.lastSeenAt,
  });
  
  factory AdminRoomDto.fromJson(Map<String, Object?> json) => _$AdminRoomDtoFromJson(json);
  
  final String key;
  final String name;
  final String? edupageId;
  final String? autoBuilding;
  final RoomType autoType;
  final int? autoFloor;
  final String? building;
  final RoomType? type;
  final int? floor;
  final int? capacity;
  final bool hidden;
  final DateTime? adminUpdatedAt;
  final String? adminUpdatedBy;
  final int sessionsPerWeek;
  final DateTime lastSeenAt;

  Map<String, Object?> toJson() => _$AdminRoomDtoToJson(this);
}
