// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_summary.dart';

part 'course_list.g.dart';

@JsonSerializable()
class CourseList {
  const CourseList({
    required this.active,
    required this.archived,
    required this.former,
  });
  
  factory CourseList.fromJson(Map<String, Object?> json) => _$CourseListFromJson(json);
  
  final List<CourseSummary> active;
  final List<CourseSummary> archived;
  final List<CourseSummary> former;

  Map<String, Object?> toJson() => _$CourseListToJson(this);
}
