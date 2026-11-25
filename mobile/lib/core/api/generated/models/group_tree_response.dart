// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_tree_leaf.dart';
import 'group_tree_program.dart';

part 'group_tree_response.g.dart';

/// Classes actives en cascade filière → niveau → TD → TP (formulaire d'inscription).
@JsonSerializable()
class GroupTreeResponse {
  const GroupTreeResponse({
    required this.programs,
    required this.unclassified,
  });
  
  factory GroupTreeResponse.fromJson(Map<String, Object?> json) => _$GroupTreeResponseFromJson(json);
  
  final List<GroupTreeProgram> programs;
  final List<GroupTreeLeaf> unclassified;

  Map<String, Object?> toJson() => _$GroupTreeResponseToJson(this);
}
