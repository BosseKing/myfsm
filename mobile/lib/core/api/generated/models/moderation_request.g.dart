// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'moderation_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ModerationRequest _$ModerationRequestFromJson(Map<String, dynamic> json) =>
    ModerationRequest(
      reason: json['reason'] == null
          ? null
          : ReportReason.fromJson(json['reason']),
      note: json['note'] as String?,
    );

Map<String, dynamic> _$ModerationRequestToJson(ModerationRequest instance) =>
    <String, dynamic>{'reason': instance.reason, 'note': instance.note};
