// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_moderation_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunityModerationRequest _$CommunityModerationRequestFromJson(
  Map<String, dynamic> json,
) => CommunityModerationRequest(
  reason: json['reason'] == null ? null : ReportReason.fromJson(json['reason']),
  note: json['note'] as String?,
);

Map<String, dynamic> _$CommunityModerationRequestToJson(
  CommunityModerationRequest instance,
) => <String, dynamic>{'reason': instance.reason, 'note': instance.note};
