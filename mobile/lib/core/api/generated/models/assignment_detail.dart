// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'assignment_summary.dart';
import 'course_file_dto.dart';
import 'group_formation.dart';

part 'assignment_detail.g.dart';

@JsonSerializable()
class AssignmentDetail {
  const AssignmentDetail({
    required this.summary,
    required this.statement,
    required this.attachments,
    required this.formation,
    required this.groupMin,
    required this.groupMax,
    required this.groupsLockAt,
    required this.showAverage,
    required this.isTeacher,
    required this.canEdit,
  });
  
  factory AssignmentDetail.fromJson(Map<String, Object?> json) => _$AssignmentDetailFromJson(json);
  
  final AssignmentSummary summary;
  final String statement;
  final List<CourseFileDto> attachments;
  final GroupFormation formation;
  final int groupMin;
  final int groupMax;
  final DateTime? groupsLockAt;
  final bool showAverage;
  final bool isTeacher;
  final bool canEdit;

  Map<String, Object?> toJson() => _$AssignmentDetailToJson(this);
}
