// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_tp.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeTp _$GroupTreeTpFromJson(Map<String, dynamic> json) => GroupTreeTp(
  tp: (json['tp'] as num?)?.toInt(),
  groupId: json['groupId'] as String,
  fullName: json['fullName'] as String,
  displayName: json['displayName'] as String?,
);

Map<String, dynamic> _$GroupTreeTpToJson(GroupTreeTp instance) =>
    <String, dynamic>{
      'tp': instance.tp,
      'groupId': instance.groupId,
      'fullName': instance.fullName,
      'displayName': instance.displayName,
    };
