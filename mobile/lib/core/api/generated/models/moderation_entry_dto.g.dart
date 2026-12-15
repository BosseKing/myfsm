// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'moderation_entry_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ModerationEntryDto _$ModerationEntryDtoFromJson(Map<String, dynamic> json) =>
    ModerationEntryDto(
      action: json['action'] as String,
      moderatorName: json['moderatorName'] as String,
      reason: json['reason'] == null
          ? null
          : ReportReason.fromJson(json['reason']),
      note: json['note'] as String?,
      createdAt: DateTime.parse(json['createdAt'] as String),
    );

Map<String, dynamic> _$ModerationEntryDtoToJson(ModerationEntryDto instance) =>
    <String, dynamic>{
      'action': instance.action,
      'moderatorName': instance.moderatorName,
      'reason': instance.reason,
      'note': instance.note,
      'createdAt': instance.createdAt.toIso8601String(),
    };
