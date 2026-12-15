// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'resource_group_dto.g.dart';

/// « 5 nouvelles ressources en Algèbre 1 » : ressources d'une matière publiées le même jour.
@JsonSerializable()
class ResourceGroupDto {
  const ResourceGroupDto({
    required this.program,
    required this.level,
    required this.subjectKey,
    required this.subjectName,
    required this.day,
    required this.count,
    required this.newCount,
    required this.latestTitles,
  });
  
  factory ResourceGroupDto.fromJson(Map<String, Object?> json) => _$ResourceGroupDtoFromJson(json);
  
  final String program;
  final int level;
  final String subjectKey;
  final String subjectName;
  final DateTime day;
  final int count;
  final int newCount;
  final List<String> latestTitles;

  Map<String, Object?> toJson() => _$ResourceGroupDtoToJson(this);
}
