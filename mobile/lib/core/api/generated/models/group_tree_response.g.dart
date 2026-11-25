// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeResponse _$GroupTreeResponseFromJson(Map<String, dynamic> json) =>
    GroupTreeResponse(
      programs: (json['programs'] as List<dynamic>)
          .map((e) => GroupTreeProgram.fromJson(e as Map<String, dynamic>))
          .toList(),
      unclassified: (json['unclassified'] as List<dynamic>)
          .map((e) => GroupTreeLeaf.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$GroupTreeResponseToJson(GroupTreeResponse instance) =>
    <String, dynamic>{
      'programs': instance.programs,
      'unclassified': instance.unclassified,
    };
