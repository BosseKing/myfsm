// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_teacher_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseTeacherDto _$CourseTeacherDtoFromJson(Map<String, dynamic> json) =>
    CourseTeacherDto(
      userId: json['userId'] as String,
      name: json['name'] as String,
      role: TeacherRole.fromJson(json['role']),
    );

Map<String, dynamic> _$CourseTeacherDtoToJson(CourseTeacherDto instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'role': instance.role,
    };
