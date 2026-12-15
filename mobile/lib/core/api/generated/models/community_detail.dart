// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_summary.dart';

part 'community_detail.g.dart';

/// Détail. ContentVisible : faux pour un non-membre d'un groupe visible (seuls le nom et la description s'affichent).///
/// Les compteurs de quota vidéo ne sont renseignés que pour les administrateurs du club.
@JsonSerializable()
class CommunityDetail {
  const CommunityDetail({
    required this.community,
    required this.description,
    required this.contact,
    required this.statusReason,
    required this.contentVisible,
    required this.canPublish,
    required this.canManage,
    required this.canUploadVideo,
    required this.videoUsedBytes,
    required this.videoQuotaBytes,
    required this.rejoinBlockedUntil,
    required this.createdAt,
    this.imageId,
  });
  
  factory CommunityDetail.fromJson(Map<String, Object?> json) => _$CommunityDetailFromJson(json);
  
  final CommunitySummary community;
  final String description;
  final String? contact;
  final String? statusReason;
  final bool contentVisible;
  final bool canPublish;
  final bool canManage;
  final bool canUploadVideo;
  final int? videoUsedBytes;
  final int? videoQuotaBytes;
  final DateTime? rejoinBlockedUntil;
  final DateTime createdAt;
  final String? imageId;

  Map<String, Object?> toJson() => _$CommunityDetailToJson(this);
}
