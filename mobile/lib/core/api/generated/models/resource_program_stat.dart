// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'resource_program_stat.g.dart';

/// Ressources en ligne d'une filière et d'un niveau.
@JsonSerializable()
class ResourceProgramStat {
  const ResourceProgramStat({
    required this.program,
    required this.level,
    required this.visible,
    required this.addedLast7Days,
    required this.subjects,
  });
  
  factory ResourceProgramStat.fromJson(Map<String, Object?> json) => _$ResourceProgramStatFromJson(json);
  
  final String program;
  final int level;
  final int visible;
  final int addedLast7Days;
  final int subjects;

  Map<String, Object?> toJson() => _$ResourceProgramStatToJson(this);
}
