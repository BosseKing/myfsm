// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'mute_dto.g.dart';

@JsonSerializable()
class MuteDto {
  const MuteDto({
    required this.key,
    required this.label,
    required this.createdAt,
  });
  
  factory MuteDto.fromJson(Map<String, Object?> json) => _$MuteDtoFromJson(json);
  
  final String key;
  final String label;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$MuteDtoToJson(this);
}
