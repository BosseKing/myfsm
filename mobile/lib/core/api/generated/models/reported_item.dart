// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_kind.dart';
import 'report_target.dart';

part 'reported_item.g.dart';

/// Publication signalée. Escalated : transmise à l'administration.
@JsonSerializable()
class ReportedItem {
  const ReportedItem({
    required this.targetType,
    required this.targetId,
    required this.postId,
    required this.communityId,
    required this.communityName,
    required this.communityKind,
    required this.authorName,
    required this.excerpt,
    required this.status,
    required this.reportCount,
    required this.reasons,
    required this.comments,
    required this.escalated,
    required this.firstReportAt,
  });
  
  factory ReportedItem.fromJson(Map<String, Object?> json) => _$ReportedItemFromJson(json);
  
  final ReportTarget targetType;
  final String targetId;
  final String postId;
  final String communityId;
  final String communityName;
  final CommunityKind communityKind;
  final String authorName;
  final String excerpt;
  final String status;
  final int reportCount;
  final Map<String, int> reasons;
  final List<String> comments;
  final bool escalated;
  final DateTime firstReportAt;

  Map<String, Object?> toJson() => _$ReportedItemToJson(this);
}
