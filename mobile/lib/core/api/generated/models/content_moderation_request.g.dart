// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'content_moderation_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ContentModerationRequest _$ContentModerationRequestFromJson(
  Map<String, dynamic> json,
) => ContentModerationRequest(
  reason: json['reason'] == null ? null : ReportReason.fromJson(json['reason']),
  note: json['note'] as String?,
);

Map<String, dynamic> _$ContentModerationRequestToJson(
  ContentModerationRequest instance,
) => <String, dynamic>{'reason': instance.reason, 'note': instance.note};
