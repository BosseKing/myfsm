// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_program_stat.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceProgramStat _$ResourceProgramStatFromJson(Map<String, dynamic> json) =>
    ResourceProgramStat(
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      visible: (json['visible'] as num).toInt(),
      addedLast7Days: (json['addedLast7Days'] as num).toInt(),
      subjects: (json['subjects'] as num).toInt(),
    );

Map<String, dynamic> _$ResourceProgramStatToJson(
  ResourceProgramStat instance,
) => <String, dynamic>{
  'program': instance.program,
  'level': instance.level,
  'visible': instance.visible,
  'addedLast7Days': instance.addedLast7Days,
  'subjects': instance.subjects,
};
