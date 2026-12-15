// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'notification_actor.g.dart';

/// Acteur affiché (photo, nom). Null : notification sans acteur (compte, modération) ou acteur masqué.
@JsonSerializable()
class NotificationActor {
  const NotificationActor({
    required this.userId,
    required this.name,
    required this.avatarUrl,
  });
  
  factory NotificationActor.fromJson(Map<String, Object?> json) => _$NotificationActorFromJson(json);
  
  final String userId;
  final String name;
  final String? avatarUrl;

  Map<String, Object?> toJson() => _$NotificationActorToJson(this);
}
