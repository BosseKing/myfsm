// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_summary.dart';

part 'reported_announcement_item.g.dart';

@JsonSerializable()
class ReportedAnnouncementItem {
  const ReportedAnnouncementItem({
    required this.announcement,
    required this.reportCount,
    required this.reasons,
    required this.comments,
  });
  
  factory ReportedAnnouncementItem.fromJson(Map<String, Object?> json) => _$ReportedAnnouncementItemFromJson(json);
  
  final AnnouncementSummary announcement;
  final int reportCount;
  final Map<String, int> reasons;
  final List<String> comments;

  Map<String, Object?> toJson() => _$ReportedAnnouncementItemToJson(this);
}
