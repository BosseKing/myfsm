// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_student_dto.dart';
import 'course_teacher_dto.dart';

part 'course_people.g.dart';

@JsonSerializable()
class CoursePeople {
  const CoursePeople({
    required this.teachers,
    required this.students,
    required this.requests,
    required this.removed,
  });
  
  factory CoursePeople.fromJson(Map<String, Object?> json) => _$CoursePeopleFromJson(json);
  
  final List<CourseTeacherDto> teachers;
  final List<CourseStudentDto> students;
  final List<CourseStudentDto> requests;
  final List<CourseStudentDto> removed;

  Map<String, Object?> toJson() => _$CoursePeopleToJson(this);
}
