// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'member_status.dart';

part 'join_course_result.g.dart';

@JsonSerializable()
class JoinCourseResult {
  const JoinCourseResult({
    required this.courseId,
    required this.title,
    required this.status,
  });
  
  factory JoinCourseResult.fromJson(Map<String, Object?> json) => _$JoinCourseResultFromJson(json);
  
  final String courseId;
  final String title;
  final MemberStatus status;

  Map<String, Object?> toJson() => _$JoinCourseResultToJson(this);
}
