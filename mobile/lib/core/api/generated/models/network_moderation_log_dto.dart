// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'person_card.dart';

part 'network_moderation_log_dto.g.dart';

/// Action : MasquageAutomatique, Retrait, Retablissement, SignalementsRejetes, Suppression, SuspensionPublication, FinSuspension. TargetType : Publication, Comment, Profil, Photo, Banniere, Compte.
@JsonSerializable()
class NetworkModerationLogDto {
  const NetworkModerationLogDto({
    required this.actorName,
    required this.action,
    required this.targetType,
    required this.targetId,
    required this.person,
    required this.reason,
    required this.note,
    required this.createdAt,
  });
  
  factory NetworkModerationLogDto.fromJson(Map<String, Object?> json) => _$NetworkModerationLogDtoFromJson(json);
  
  final String actorName;
  final String action;
  final String targetType;
  final String targetId;
  final PersonCard? person;
  final String? reason;
  final String? note;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$NetworkModerationLogDtoToJson(this);
}
