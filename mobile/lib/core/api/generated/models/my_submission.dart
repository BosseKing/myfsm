// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'grade_view.dart';
import 'student_group_dto.dart';
import 'submission_status.dart';
import 'version_dto.dart';

part 'my_submission.g.dart';

@JsonSerializable()
class MySubmission {
  const MySubmission({
    required this.status,
    required this.effectiveDue,
    required this.canSubmit,
    required this.cannotSubmitReason,
    required this.submissionId,
    required this.versions,
    required this.grade,
    required this.group,
    required this.readOnly,
  });
  
  factory MySubmission.fromJson(Map<String, Object?> json) => _$MySubmissionFromJson(json);
  
  final SubmissionStatus status;
  final DateTime effectiveDue;
  final bool canSubmit;
  final String? cannotSubmitReason;
  final String? submissionId;
  final List<VersionDto> versions;
  final GradeView? grade;
  final StudentGroupDto? group;
  final bool readOnly;

  Map<String, Object?> toJson() => _$MySubmissionToJson(this);
}
