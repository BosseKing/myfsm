// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_type.dart';

part 'update_room_request.g.dart';

@JsonSerializable()
class UpdateRoomRequest {
  const UpdateRoomRequest({
    required this.building,
    required this.type,
    required this.floor,
    required this.capacity,
    required this.hidden,
  });
  
  factory UpdateRoomRequest.fromJson(Map<String, Object?> json) => _$UpdateRoomRequestFromJson(json);
  
  /// Null : bâtiment déduit du nom.
  final String? building;

  /// Null : type déduit du nom.
  final RoomType? type;

  /// Null : étage déduit du nom.
  final int? floor;

  /// Nombre de places (null : inconnu).
  final int? capacity;

  /// Pas une salle de cours : masquée des listes.
  final bool hidden;

  Map<String, Object?> toJson() => _$UpdateRoomRequestToJson(this);
}
