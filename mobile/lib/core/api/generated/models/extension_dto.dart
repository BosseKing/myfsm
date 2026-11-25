// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'extension_dto.g.dart';

@JsonSerializable()
class ExtensionDto {
  const ExtensionDto({
    required this.id,
    required this.userId,
    required this.groupId,
    required this.name,
    required this.dueAt,
  });
  
  factory ExtensionDto.fromJson(Map<String, Object?> json) => _$ExtensionDtoFromJson(json);
  
  final String id;
  final String? userId;
  final String? groupId;
  final String name;
  final DateTime dueAt;

  Map<String, Object?> toJson() => _$ExtensionDtoToJson(this);
}
