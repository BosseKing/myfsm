// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_leaf.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeLeaf _$GroupTreeLeafFromJson(Map<String, dynamic> json) =>
    GroupTreeLeaf(
      groupId: json['groupId'] as String,
      fullName: json['fullName'] as String,
      displayName: json['displayName'] as String?,
    );

Map<String, dynamic> _$GroupTreeLeafToJson(GroupTreeLeaf instance) =>
    <String, dynamic>{
      'groupId': instance.groupId,
      'fullName': instance.fullName,
      'displayName': instance.displayName,
    };
