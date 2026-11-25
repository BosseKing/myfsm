// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'room_dto.dart';
import 'room_period_dto.dart';
import 'room_type.dart';

part 'room_filters_response.g.dart';

/// Rooms : catalogue des salles visibles, triées par nom (recherche « Trouver une salle »).
@JsonSerializable()
class RoomFiltersResponse {
  const RoomFiltersResponse({
    required this.buildings,
    required this.types,
    required this.periods,
    required this.validFrom,
    required this.validTo,
    required this.today,
    required this.syncedAt,
    required this.rooms,
  });
  
  factory RoomFiltersResponse.fromJson(Map<String, Object?> json) => _$RoomFiltersResponseFromJson(json);
  
  final List<String> buildings;
  final List<RoomType> types;
  final List<RoomPeriodDto> periods;
  final DateTime? validFrom;
  final DateTime? validTo;
  final DateTime today;
  final DateTime? syncedAt;
  final List<RoomDto> rooms;

  Map<String, Object?> toJson() => _$RoomFiltersResponseToJson(this);
}
