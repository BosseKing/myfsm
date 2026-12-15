// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_import_result.dart';

part 'group_sync_status_response.g.dart';

/// Dernière synchronisation, et dernière synchronisation réussie.
@JsonSerializable()
class GroupSyncStatusResponse {
  const GroupSyncStatusResponse({
    required this.lastRun,
    required this.lastSuccessfulRun,
  });
  
  factory GroupSyncStatusResponse.fromJson(Map<String, Object?> json) => _$GroupSyncStatusResponseFromJson(json);
  
  final GroupImportResult? lastRun;
  final GroupImportResult? lastSuccessfulRun;

  Map<String, Object?> toJson() => _$GroupSyncStatusResponseToJson(this);
}
