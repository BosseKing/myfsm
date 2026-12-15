// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'people_limit_dto.g.dart';

/// Compte qui a atteint le plafond horaire de recherches de personnes (sans les termes recherchés).
@JsonSerializable()
class PeopleLimitDto {
  const PeopleLimitDto({
    required this.userId,
    required this.name,
    required this.role,
    required this.hours,
    required this.lastAt,
  });
  
  factory PeopleLimitDto.fromJson(Map<String, Object?> json) => _$PeopleLimitDtoFromJson(json);
  
  final String userId;
  final String name;
  final String role;
  final int hours;
  final DateTime lastAt;

  Map<String, Object?> toJson() => _$PeopleLimitDtoToJson(this);
}
