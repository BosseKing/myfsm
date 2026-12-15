// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_sync_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupSyncRequest _$GroupSyncRequestFromJson(Map<String, dynamic> json) =>
    GroupSyncRequest(
      groups: (json['groups'] as List<dynamic>)
          .map((e) => GroupSyncItem.fromJson(e as Map<String, dynamic>))
          .toList(),
      edupageYear: (json['edupageYear'] as num?)?.toInt(),
    );

Map<String, dynamic> _$GroupSyncRequestToJson(GroupSyncRequest instance) =>
    <String, dynamic>{
      'groups': instance.groups,
      'edupageYear': instance.edupageYear,
    };
