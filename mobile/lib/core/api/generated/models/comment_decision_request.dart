// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'comment_decision_request.g.dart';

@JsonSerializable()
class CommentDecisionRequest {
  const CommentDecisionRequest({
    required this.reason,
    required this.note,
  });
  
  factory CommentDecisionRequest.fromJson(Map<String, Object?> json) => _$CommentDecisionRequestFromJson(json);
  
  final ReportReason? reason;
  final String? note;

  Map<String, Object?> toJson() => _$CommentDecisionRequestToJson(this);
}
