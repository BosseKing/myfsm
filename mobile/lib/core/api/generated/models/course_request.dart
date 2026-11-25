// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'semester.dart';

part 'course_request.g.dart';

@JsonSerializable()
class CourseRequest {
  const CourseRequest({
    required this.title,
    required this.description,
    required this.subjectKey,
    required this.program,
    required this.level,
    required this.semester,
    required this.classIds,
  });
  
  factory CourseRequest.fromJson(Map<String, Object?> json) => _$CourseRequestFromJson(json);
  
  final String title;
  final String? description;
  final String subjectKey;
  final String program;
  final int level;
  final Semester semester;
  final List<String> classIds;

  Map<String, Object?> toJson() => _$CourseRequestToJson(this);
}
