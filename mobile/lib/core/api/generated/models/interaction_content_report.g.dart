// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'interaction_content_report.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InteractionContentReport _$InteractionContentReportFromJson(
  Map<String, dynamic> json,
) => InteractionContentReport(
  content: ContentRef.fromJson(json['content'] as Map<String, dynamic>),
  reason: ReportReason.fromJson(json['reason']),
  comment: json['comment'] as String?,
);

Map<String, dynamic> _$InteractionContentReportToJson(
  InteractionContentReport instance,
) => <String, dynamic>{
  'content': instance.content,
  'reason': instance.reason,
  'comment': instance.comment,
};
