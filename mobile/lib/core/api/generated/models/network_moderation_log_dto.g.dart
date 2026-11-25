// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_moderation_log_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkModerationLogDto _$NetworkModerationLogDtoFromJson(
  Map<String, dynamic> json,
) => NetworkModerationLogDto(
  actorName: json['actorName'] as String,
  action: json['action'] as String,
  targetType: json['targetType'] as String,
  targetId: json['targetId'] as String,
  person: json['person'] == null
      ? null
      : PersonCard.fromJson(json['person'] as Map<String, dynamic>),
  reason: json['reason'] as String?,
  note: json['note'] as String?,
  createdAt: DateTime.parse(json['createdAt'] as String),
);

Map<String, dynamic> _$NetworkModerationLogDtoToJson(
  NetworkModerationLogDto instance,
) => <String, dynamic>{
  'actorName': instance.actorName,
  'action': instance.action,
  'targetType': instance.targetType,
  'targetId': instance.targetId,
  'person': instance.person,
  'reason': instance.reason,
  'note': instance.note,
  'createdAt': instance.createdAt.toIso8601String(),
};
