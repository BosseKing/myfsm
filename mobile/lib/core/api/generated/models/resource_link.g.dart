// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_link.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceLink _$ResourceLinkFromJson(Map<String, dynamic> json) => ResourceLink(
  id: json['id'] as String,
  title: json['title'] as String,
  type: json['type'] as String,
  subjectName: json['subjectName'] as String,
  program: json['program'] as String,
  level: (json['level'] as num).toInt(),
);

Map<String, dynamic> _$ResourceLinkToJson(ResourceLink instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'type': instance.type,
      'subjectName': instance.subjectName,
      'program': instance.program,
      'level': instance.level,
    };
