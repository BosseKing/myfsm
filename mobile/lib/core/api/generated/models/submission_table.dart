// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'assignment_detail.dart';
import 'extension_dto.dart';
import 'submission_row.dart';

part 'submission_table.g.dart';

@JsonSerializable()
class SubmissionTable {
  const SubmissionTable({
    required this.assignment,
    required this.rows,
    required this.extensions,
    required this.average,
    required this.published,
    required this.drafts,
  });
  
  factory SubmissionTable.fromJson(Map<String, Object?> json) => _$SubmissionTableFromJson(json);
  
  final AssignmentDetail assignment;
  final List<SubmissionRow> rows;
  final List<ExtensionDto> extensions;
  final double? average;
  final int published;
  final int drafts;

  Map<String, Object?> toJson() => _$SubmissionTableToJson(this);
}
