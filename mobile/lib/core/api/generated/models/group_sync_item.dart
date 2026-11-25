// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'group_sync_item.g.dart';

@JsonSerializable()
class GroupSyncItem {
  const GroupSyncItem({
    required this.edupageId,
    required this.name,
    this.displayName,
  });
  
  factory GroupSyncItem.fromJson(Map<String, Object?> json) => _$GroupSyncItemFromJson(json);
  
  /// Identifiant EduPage de la classe.
  final String edupageId;

  /// Nom court (ex : LEEA1ATD1TP2).
  final String name;

  /// Nom long, facultatif.
  final String? displayName;

  Map<String, Object?> toJson() => _$GroupSyncItemToJson(this);
}
