// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_tree_td.dart';

part 'group_tree_level.g.dart';

@JsonSerializable()
class GroupTreeLevel {
  const GroupTreeLevel({
    required this.level,
    required this.tds,
  });
  
  factory GroupTreeLevel.fromJson(Map<String, Object?> json) => _$GroupTreeLevelFromJson(json);
  
  final int level;
  final List<GroupTreeTd> tds;

  Map<String, Object?> toJson() => _$GroupTreeLevelToJson(this);
}
