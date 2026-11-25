// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'interaction_report_request.g.dart';

@JsonSerializable()
class InteractionReportRequest {
  const InteractionReportRequest({
    required this.reason,
    required this.comment,
  });
  
  factory InteractionReportRequest.fromJson(Map<String, Object?> json) => _$InteractionReportRequestFromJson(json);
  
  final ReportReason reason;
  final String? comment;

  Map<String, Object?> toJson() => _$InteractionReportRequestToJson(this);
}
