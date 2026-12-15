// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_tree_program.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTreeProgram _$GroupTreeProgramFromJson(Map<String, dynamic> json) =>
    GroupTreeProgram(
      program: json['program'] as String,
      name: json['name'] as String,
      category: ProgramCategory.fromJson(json['category']),
      levels: (json['levels'] as List<dynamic>)
          .map((e) => GroupTreeLevel.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$GroupTreeProgramToJson(GroupTreeProgram instance) =>
    <String, dynamic>{
      'program': instance.program,
      'name': instance.name,
      'category': instance.category,
      'levels': instance.levels,
    };
