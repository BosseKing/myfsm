// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_sync_item.dart';

part 'group_sync_request.g.dart';

/// Liste complète des classes : celles absentes seront désactivées (sauf garde-fou).
@JsonSerializable()
class GroupSyncRequest {
  const GroupSyncRequest({
    required this.groups,
    this.edupageYear,
  });
  
  factory GroupSyncRequest.fromJson(Map<String, Object?> json) => _$GroupSyncRequestFromJson(json);
  
  /// Classes.
  final List<GroupSyncItem> groups;

  /// Année EduPage (ex : 2026) ; facultative.
  final int? edupageYear;

  Map<String, Object?> toJson() => _$GroupSyncRequestToJson(this);
}
