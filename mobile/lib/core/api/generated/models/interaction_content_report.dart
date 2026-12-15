// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'content_ref.dart';
import 'report_reason.dart';

part 'interaction_content_report.g.dart';

@JsonSerializable()
class InteractionContentReport {
  const InteractionContentReport({
    required this.content,
    required this.reason,
    required this.comment,
  });
  
  factory InteractionContentReport.fromJson(Map<String, Object?> json) => _$InteractionContentReportFromJson(json);
  
  final ContentRef content;
  final ReportReason reason;
  final String? comment;

  Map<String, Object?> toJson() => _$InteractionContentReportToJson(this);
}
