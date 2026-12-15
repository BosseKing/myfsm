// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_tree_tp.g.dart';

/// Feuille sélectionnable. Tp est null pour une classe sans TP.
@JsonSerializable()
class GroupTreeTp {
  const GroupTreeTp({
    required this.tp,
    required this.groupId,
    required this.fullName,
    required this.displayName,
  });
  
  factory GroupTreeTp.fromJson(Map<String, Object?> json) => _$GroupTreeTpFromJson(json);
  
  final int? tp;
  final String groupId;
  final String fullName;
  final String? displayName;

  Map<String, Object?> toJson() => _$GroupTreeTpToJson(this);
}
