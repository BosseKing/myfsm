// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_type.dart';

part 'room_dto.g.dart';

/// Salle : valeurs de l'admin si elles existent, sinon celles déduites du nom EduPage.
@JsonSerializable()
class RoomDto {
  const RoomDto({
    required this.key,
    required this.name,
    required this.building,
    required this.type,
    required this.floor,
    required this.capacity,
  });
  
  factory RoomDto.fromJson(Map<String, Object?> json) => _$RoomDtoFromJson(json);
  
  final String key;
  final String name;
  final String? building;
  final RoomType type;
  final int? floor;
  final int? capacity;

  Map<String, Object?> toJson() => _$RoomDtoToJson(this);
}
