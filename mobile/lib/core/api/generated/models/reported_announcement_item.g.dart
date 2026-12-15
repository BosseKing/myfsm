// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'reported_announcement_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ReportedAnnouncementItem _$ReportedAnnouncementItemFromJson(
  Map<String, dynamic> json,
) => ReportedAnnouncementItem(
  announcement: AnnouncementSummary.fromJson(
    json['announcement'] as Map<String, dynamic>,
  ),
  reportCount: (json['reportCount'] as num).toInt(),
  reasons: Map<String, int>.from(json['reasons'] as Map),
  comments: (json['comments'] as List<dynamic>)
      .map((e) => e as String)
      .toList(),
);

Map<String, dynamic> _$ReportedAnnouncementItemToJson(
  ReportedAnnouncementItem instance,
) => <String, dynamic>{
  'announcement': instance.announcement,
  'reportCount': instance.reportCount,
  'reasons': instance.reasons,
  'comments': instance.comments,
};
