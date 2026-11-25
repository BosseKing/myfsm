// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'group_formation.dart';
import 'late_policy.dart';
import 'submission_mode.dart';

part 'assignment_request.g.dart';

@JsonSerializable()
class AssignmentRequest {
  const AssignmentRequest({
    required this.title,
    required this.statement,
    required this.due,
    required this.maxPoints,
    required this.mode,
    required this.groupMin,
    required this.groupMax,
    required this.formation,
    required this.groupsLock,
    required this.latePolicy,
    required this.showAverage,
    required this.attachmentIds,
  });
  
  factory AssignmentRequest.fromJson(Map<String, Object?> json) => _$AssignmentRequestFromJson(json);
  
  final String title;
  final String statement;
  final String due;
  final double maxPoints;
  final SubmissionMode mode;
  final int? groupMin;
  final int? groupMax;
  final GroupFormation? formation;
  final String? groupsLock;
  final LatePolicy latePolicy;
  final bool showAverage;
  final List<String>? attachmentIds;

  Map<String, Object?> toJson() => _$AssignmentRequestToJson(this);
}
