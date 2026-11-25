// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_category.dart';
import 'target_request.dart';

part 'announcement_request.g.dart';

/// Création ou modification. IsImportant : épinglée jusqu'à PinnedUntil (30 jours au plus).///
/// ExpiresAt : facultatif, l'annonce sort du fil ensuite. FileIds : pièces jointes envoyées avant (5 au plus).
@JsonSerializable()
class AnnouncementRequest {
  const AnnouncementRequest({
    required this.title,
    required this.body,
    required this.category,
    required this.targets,
    required this.fileIds,
    required this.isImportant,
    required this.pinnedUntil,
    required this.expiresAt,
    this.resourceIds,
    this.commentsEnabled = true,
  });
  
  factory AnnouncementRequest.fromJson(Map<String, Object?> json) => _$AnnouncementRequestFromJson(json);
  
  final String title;
  final String body;
  final AnnouncementCategory category;
  final List<TargetRequest> targets;
  final List<String>? fileIds;
  final bool isImportant;
  final DateTime? pinnedUntil;
  final DateTime? expiresAt;
  final bool commentsEnabled;
  final List<String>? resourceIds;

  Map<String, Object?> toJson() => _$AnnouncementRequestToJson(this);
}
