// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_sync_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupSyncItem _$GroupSyncItemFromJson(Map<String, dynamic> json) =>
    GroupSyncItem(
      edupageId: json['edupageId'] as String,
      name: json['name'] as String,
      displayName: json['displayName'] as String?,
    );

Map<String, dynamic> _$GroupSyncItemToJson(GroupSyncItem instance) =>
    <String, dynamic>{
      'edupageId': instance.edupageId,
      'name': instance.name,
      'displayName': instance.displayName,
    };
