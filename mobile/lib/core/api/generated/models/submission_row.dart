// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'grade_row_dto.dart';
import 'submission_status.dart';

part 'submission_row.g.dart';

@JsonSerializable()
class SubmissionRow {
  const SubmissionRow({
    required this.key,
    required this.userId,
    required this.groupId,
    required this.name,
    required this.className,
    required this.status,
    required this.effectiveDue,
    required this.lastSubmittedAt,
    required this.versionCount,
    required this.submissionId,
    required this.leftCourse,
    required this.grades,
  });
  
  factory SubmissionRow.fromJson(Map<String, Object?> json) => _$SubmissionRowFromJson(json);
  
  final String key;
  final String? userId;
  final String? groupId;
  final String name;
  final String? className;
  final SubmissionStatus status;
  final DateTime effectiveDue;
  final DateTime? lastSubmittedAt;
  final int versionCount;
  final String? submissionId;
  final bool leftCourse;
  final List<GradeRowDto> grades;

  Map<String, Object?> toJson() => _$SubmissionRowToJson(this);
}
