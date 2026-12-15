// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'announcement_stats_response.g.dart';

/// Chiffres des annonces pour le tableau de bord de l'administration.
@JsonSerializable()
class AnnouncementStatsResponse {
  const AnnouncementStatsResponse({
    required this.online,
    required this.publishedLast7Days,
    required this.commentsLast7Days,
    required this.pinned,
    required this.reportedAnnouncements,
    required this.commentsToModerate,
    required this.publishedLast7DaysByRole,
  });
  
  factory AnnouncementStatsResponse.fromJson(Map<String, Object?> json) => _$AnnouncementStatsResponseFromJson(json);
  
  final int online;
  final int publishedLast7Days;
  final int commentsLast7Days;
  final int pinned;
  final int reportedAnnouncements;
  final int commentsToModerate;
  final Map<String, int> publishedLast7DaysByRole;

  Map<String, Object?> toJson() => _$AnnouncementStatsResponseToJson(this);
}
