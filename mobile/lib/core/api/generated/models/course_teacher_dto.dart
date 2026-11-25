// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'teacher_role.dart';

part 'course_teacher_dto.g.dart';

@JsonSerializable()
class CourseTeacherDto {
  const CourseTeacherDto({
    required this.userId,
    required this.name,
    required this.role,
  });
  
  factory CourseTeacherDto.fromJson(Map<String, Object?> json) => _$CourseTeacherDtoFromJson(json);
  
  final String userId;
  final String name;
  final TeacherRole role;

  Map<String, Object?> toJson() => _$CourseTeacherDtoToJson(this);
}
