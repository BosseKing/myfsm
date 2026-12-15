// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'shared_resource.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SharedResource _$SharedResourceFromJson(Map<String, dynamic> json) =>
    SharedResource(
      id: json['id'] as String,
      title: json['title'] as String,
      type: json['type'] as String,
      subjectName: json['subjectName'] as String,
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      createdAt: DateTime.parse(json['createdAt'] as String),
    );

Map<String, dynamic> _$SharedResourceToJson(SharedResource instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'type': instance.type,
      'subjectName': instance.subjectName,
      'program': instance.program,
      'level': instance.level,
      'createdAt': instance.createdAt.toIso8601String(),
    };
