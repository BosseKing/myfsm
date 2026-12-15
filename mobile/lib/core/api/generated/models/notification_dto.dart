// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'notification_actor.dart';
import 'notification_category.dart';
import 'notification_kind.dart';

part 'notification_dto.g.dart';

/// Notification prête à afficher.<br />.///
/// Unavailable : le contenu source est supprimé, masqué ou devenu inaccessible : « Contenu indisponible », sans texte ni lien.
@JsonSerializable()
class NotificationDto {
  const NotificationDto({
    required this.id,
    required this.kind,
    required this.category,
    required this.text,
    required this.url,
    required this.unavailable,
    required this.read,
    required this.updatedAt,
    required this.actor,
    required this.actorCount,
  });
  
  factory NotificationDto.fromJson(Map<String, Object?> json) => _$NotificationDtoFromJson(json);
  
  final String id;
  final NotificationKind kind;
  final NotificationCategory category;
  final String text;
  final String? url;
  final bool unavailable;
  final bool read;
  final DateTime updatedAt;
  final NotificationActor? actor;
  final int actorCount;

  Map<String, Object?> toJson() => _$NotificationDtoToJson(this);
}
