// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'notification_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NotificationDto _$NotificationDtoFromJson(Map<String, dynamic> json) =>
    NotificationDto(
      id: json['id'] as String,
      kind: NotificationKind.fromJson(json['kind']),
      category: NotificationCategory.fromJson(json['category']),
      text: json['text'] as String,
      url: json['url'] as String?,
      unavailable: json['unavailable'] as bool,
      read: json['read'] as bool,
      updatedAt: DateTime.parse(json['updatedAt'] as String),
      actor: json['actor'] == null
          ? null
          : NotificationActor.fromJson(json['actor'] as Map<String, dynamic>),
      actorCount: (json['actorCount'] as num).toInt(),
    );

Map<String, dynamic> _$NotificationDtoToJson(NotificationDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'kind': instance.kind,
      'category': instance.category,
      'text': instance.text,
      'url': instance.url,
      'unavailable': instance.unavailable,
      'read': instance.read,
      'updatedAt': instance.updatedAt.toIso8601String(),
      'actor': instance.actor,
      'actorCount': instance.actorCount,
    };
