// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'comment_decision_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommentDecisionRequest _$CommentDecisionRequestFromJson(
  Map<String, dynamic> json,
) => CommentDecisionRequest(
  reason: json['reason'] == null ? null : ReportReason.fromJson(json['reason']),
  note: json['note'] as String?,
);

Map<String, dynamic> _$CommentDecisionRequestToJson(
  CommentDecisionRequest instance,
) => <String, dynamic>{'reason': instance.reason, 'note': instance.note};
