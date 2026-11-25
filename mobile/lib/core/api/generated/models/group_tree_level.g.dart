// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_level.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeLevel _$GroupTreeLevelFromJson(Map<String, dynamic> json) =>
    GroupTreeLevel(
      level: (json['level'] as num).toInt(),
      tds: (json['tds'] as List<dynamic>)
          .map((e) => GroupTreeTd.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$GroupTreeLevelToJson(GroupTreeLevel instance) =>
    <String, dynamic>{'level': instance.level, 'tds': instance.tds};
