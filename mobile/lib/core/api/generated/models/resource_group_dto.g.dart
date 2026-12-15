// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_group_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceGroupDto _$ResourceGroupDtoFromJson(Map<String, dynamic> json) =>
    ResourceGroupDto(
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      subjectKey: json['subjectKey'] as String,
      subjectName: json['subjectName'] as String,
      day: DateTime.parse(json['day'] as String),
      count: (json['count'] as num).toInt(),
      newCount: (json['newCount'] as num).toInt(),
      latestTitles: (json['latestTitles'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$ResourceGroupDtoToJson(ResourceGroupDto instance) =>
    <String, dynamic>{
      'program': instance.program,
      'level': instance.level,
      'subjectKey': instance.subjectKey,
      'subjectName': instance.subjectName,
      'day': instance.day.toIso8601String(),
      'count': instance.count,
      'newCount': instance.newCount,
      'latestTitles': instance.latestTitles,
    };
