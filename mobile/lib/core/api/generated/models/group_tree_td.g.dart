// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_td.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeTd _$GroupTreeTdFromJson(Map<String, dynamic> json) => GroupTreeTd(
  td: (json['td'] as num?)?.toInt(),
  section: json['section'] as String?,
  tps: (json['tps'] as List<dynamic>)
      .map((e) => GroupTreeTp.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$GroupTreeTdToJson(GroupTreeTd instance) =>
    <String, dynamic>{
      'td': instance.td,
      'section': instance.section,
      'tps': instance.tps,
    };
