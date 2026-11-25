// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_tree_level.dart';
import 'program_category.dart';

part 'group_tree_program.g.dart';

/// Program : code EduPage (LEEA) ; Name : nom complet affiché ; Category : type de diplôme.
@JsonSerializable()
class GroupTreeProgram {
  const GroupTreeProgram({
    required this.program,
    required this.name,
    required this.category,
    required this.levels,
  });
  
  factory GroupTreeProgram.fromJson(Map<String, Object?> json) => _$GroupTreeProgramFromJson(json);
  
  final String program;
  final String name;
  final ProgramCategory category;
  final List<GroupTreeLevel> levels;

  Map<String, Object?> toJson() => _$GroupTreeProgramToJson(this);
}
