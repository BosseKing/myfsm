// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_summary.dart';
import 'attachment_dto.dart';
import 'resource_link.dart';
import 'target_dto.dart';

part 'announcement_detail.g.dart';

/// Détail, avec les droits de l'appelant. ReportCount : visible par l'auteur et l'administration.
@JsonSerializable()
class AnnouncementDetail {
  const AnnouncementDetail({
    required this.announcement,
    required this.body,
    required this.targetDetails,
    required this.attachments,
    required this.commentsEnabled,
    required this.canComment,
    required this.canEdit,
    required this.canModerate,
    required this.reportCount,
    required this.reportedByMe,
    required this.removalReason,
    required this.resources,
  });
  
  factory AnnouncementDetail.fromJson(Map<String, Object?> json) => _$AnnouncementDetailFromJson(json);
  
  final AnnouncementSummary announcement;
  final String body;
  final List<TargetDto> targetDetails;
  final List<AttachmentDto> attachments;
  final bool commentsEnabled;
  final bool canComment;
  final bool canEdit;
  final bool canModerate;
  final int reportCount;
  final bool reportedByMe;
  final String? removalReason;
  final List<ResourceLink> resources;

  Map<String, Object?> toJson() => _$AnnouncementDetailToJson(this);
}
