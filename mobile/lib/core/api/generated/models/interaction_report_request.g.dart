// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'interaction_report_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InteractionReportRequest _$InteractionReportRequestFromJson(
  Map<String, dynamic> json,
) => InteractionReportRequest(
  reason: ReportReason.fromJson(json['reason']),
  comment: json['comment'] as String?,
);

Map<String, dynamic> _$InteractionReportRequestToJson(
  InteractionReportRequest instance,
) => <String, dynamic>{'reason': instance.reason, 'comment': instance.comment};
