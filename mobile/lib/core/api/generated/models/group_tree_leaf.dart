// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_tree_leaf.g.dart';

/// Classe dont le nom ne respecte pas le format : proposée à part.
@JsonSerializable()
class GroupTreeLeaf {
  const GroupTreeLeaf({
    required this.groupId,
    required this.fullName,
    required this.displayName,
  });
  
  factory GroupTreeLeaf.fromJson(Map<String, Object?> json) => _$GroupTreeLeafFromJson(json);
  
  final String groupId;
  final String fullName;
  final String? displayName;

  Map<String, Object?> toJson() => _$GroupTreeLeafToJson(this);
}
