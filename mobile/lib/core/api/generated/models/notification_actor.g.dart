// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'notification_actor.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NotificationActor _$NotificationActorFromJson(Map<String, dynamic> json) =>
    NotificationActor(
      userId: json['userId'] as String,
      name: json['name'] as String,
      avatarUrl: json['avatarUrl'] as String?,
    );

Map<String, dynamic> _$NotificationActorToJson(NotificationActor instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'avatarUrl': instance.avatarUrl,
    };
