// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'late_policy.dart';
import 'submission_mode.dart';
import 'submission_status.dart';

part 'assignment_summary.g.dart';

@JsonSerializable()
class AssignmentSummary {
  const AssignmentSummary({
    required this.id,
    required this.courseId,
    required this.courseTitle,
    required this.title,
    required this.dueAt,
    required this.myDueAt,
    required this.maxPoints,
    required this.mode,
    required this.latePolicy,
    required this.myStatus,
    required this.submitted,
    required this.expected,
    required this.toGrade,
  });
  
  factory AssignmentSummary.fromJson(Map<String, Object?> json) => _$AssignmentSummaryFromJson(json);
  
  final String id;
  final String courseId;
  final String courseTitle;
  final String title;
  final DateTime dueAt;
  final DateTime myDueAt;
  final double maxPoints;
  final SubmissionMode mode;
  final LatePolicy latePolicy;
  final SubmissionStatus? myStatus;
  final int? submitted;
  final int? expected;
  final int? toGrade;

  Map<String, Object?> toJson() => _$AssignmentSummaryToJson(this);
}
