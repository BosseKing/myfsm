// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'member_source.dart';

part 'course_student_dto.g.dart';

@JsonSerializable()
class CourseStudentDto {
  const CourseStudentDto({
    required this.userId,
    required this.name,
    required this.className,
    required this.origin,
    required this.since,
  });
  
  factory CourseStudentDto.fromJson(Map<String, Object?> json) => _$CourseStudentDtoFromJson(json);
  
  final String userId;
  final String name;
  final String? className;
  final MemberSource origin;
  final DateTime? since;

  Map<String, Object?> toJson() => _$CourseStudentDtoToJson(this);
}
