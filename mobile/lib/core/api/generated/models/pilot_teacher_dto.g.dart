// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'pilot_teacher_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PilotTeacherDto _$PilotTeacherDtoFromJson(Map<String, dynamic> json) =>
    PilotTeacherDto(
      userId: json['userId'] as String,
      name: json['name'] as String,
      addedAt: DateTime.parse(json['addedAt'] as String),
      courseCount: (json['courseCount'] as num).toInt(),
    );

Map<String, dynamic> _$PilotTeacherDtoToJson(PilotTeacherDto instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'addedAt': instance.addedAt.toIso8601String(),
      'courseCount': instance.courseCount,
    };
