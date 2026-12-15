// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_status.dart';
import 'semester.dart';

part 'course_summary.g.dart';

@JsonSerializable()
class CourseSummary {
  const CourseSummary({
    required this.id,
    required this.title,
    required this.subjectName,
    required this.program,
    required this.level,
    required this.semester,
    required this.academicYear,
    required this.status,
    required this.myRole,
    required this.teachers,
    required this.classes,
    required this.toDo,
  });
  
  factory CourseSummary.fromJson(Map<String, Object?> json) => _$CourseSummaryFromJson(json);
  
  final String id;
  final String title;
  final String subjectName;
  final String program;
  final int level;
  final Semester semester;
  final String academicYear;
  final CourseStatus status;
  final String myRole;
  final List<String> teachers;
  final List<String> classes;
  final int toDo;

  Map<String, Object?> toJson() => _$CourseSummaryToJson(this);
}
