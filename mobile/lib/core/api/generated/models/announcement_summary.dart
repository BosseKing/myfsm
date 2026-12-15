// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_category.dart';
import 'announcement_status.dart';
import 'author_role.dart';

part 'announcement_summary.g.dart';

/// Annonce dans une liste (fil, mes annonces). IsPinned : épinglée en ce moment. IsNew : arrivée depuis la.///
/// dernière visite du fil (jamais pour mes propres annonces).
@JsonSerializable()
class AnnouncementSummary {
  const AnnouncementSummary({
    required this.id,
    required this.title,
    required this.excerpt,
    required this.category,
    required this.authorName,
    required this.authorRole,
    required this.targets,
    required this.isImportant,
    required this.isPinned,
    required this.pinnedUntil,
    required this.expiresAt,
    required this.isExpired,
    required this.createdAt,
    required this.editedAt,
    required this.attachmentCount,
    required this.commentCount,
    required this.status,
    required this.isMine,
    required this.isNew,
    this.lastCommentAt,
  });
  
  factory AnnouncementSummary.fromJson(Map<String, Object?> json) => _$AnnouncementSummaryFromJson(json);
  
  final String id;
  final String title;
  final String excerpt;
  final AnnouncementCategory category;
  final String authorName;
  final AuthorRole authorRole;
  final List<String> targets;
  final bool isImportant;
  final bool isPinned;
  final DateTime? pinnedUntil;
  final DateTime? expiresAt;
  final bool isExpired;
  final DateTime createdAt;
  final DateTime? editedAt;
  final int attachmentCount;
  final int commentCount;
  final AnnouncementStatus status;
  final bool isMine;
  final bool isNew;
  final DateTime? lastCommentAt;

  Map<String, Object?> toJson() => _$AnnouncementSummaryToJson(this);
}
