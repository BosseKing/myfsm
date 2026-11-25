// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_sync_status_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupSyncStatusResponse _$GroupSyncStatusResponseFromJson(
  Map<String, dynamic> json,
) => GroupSyncStatusResponse(
  lastRun: json['lastRun'] == null
      ? null
      : GroupImportResult.fromJson(json['lastRun'] as Map<String, dynamic>),
  lastSuccessfulRun: json['lastSuccessfulRun'] == null
      ? null
      : GroupImportResult.fromJson(
          json['lastSuccessfulRun'] as Map<String, dynamic>,
        ),
);

Map<String, dynamic> _$GroupSyncStatusResponseToJson(
  GroupSyncStatusResponse instance,
) => <String, dynamic>{
  'lastRun': instance.lastRun,
  'lastSuccessfulRun': instance.lastSuccessfulRun,
};
