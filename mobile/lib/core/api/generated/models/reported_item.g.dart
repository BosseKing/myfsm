// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'reported_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ReportedItem _$ReportedItemFromJson(Map<String, dynamic> json) => ReportedItem(
  targetType: ReportTarget.fromJson(json['targetType']),
  targetId: json['targetId'] as String,
  postId: json['postId'] as String,
  communityId: json['communityId'] as String,
  communityName: json['communityName'] as String,
  communityKind: CommunityKind.fromJson(json['communityKind']),
  authorName: json['authorName'] as String,
  excerpt: json['excerpt'] as String,
  status: json['status'] as String,
  reportCount: (json['reportCount'] as num).toInt(),
  reasons: Map<String, int>.from(json['reasons'] as Map),
  comments: (json['comments'] as List<dynamic>)
      .map((e) => e as String)
      .toList(),
  escalated: json['escalated'] as bool,
  firstReportAt: DateTime.parse(json['firstReportAt'] as String),
);

Map<String, dynamic> _$ReportedItemToJson(ReportedItem instance) =>
    <String, dynamic>{
      'targetType': instance.targetType,
      'targetId': instance.targetId,
      'postId': instance.postId,
      'communityId': instance.communityId,
      'communityName': instance.communityName,
      'communityKind': instance.communityKind,
      'authorName': instance.authorName,
      'excerpt': instance.excerpt,
      'status': instance.status,
      'reportCount': instance.reportCount,
      'reasons': instance.reasons,
      'comments': instance.comments,
      'escalated': instance.escalated,
      'firstReportAt': instance.firstReportAt.toIso8601String(),
    };
