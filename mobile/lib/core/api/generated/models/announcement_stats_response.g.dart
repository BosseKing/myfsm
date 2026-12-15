// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'announcement_stats_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AnnouncementStatsResponse _$AnnouncementStatsResponseFromJson(
  Map<String, dynamic> json,
) => AnnouncementStatsResponse(
  online: (json['online'] as num).toInt(),
  publishedLast7Days: (json['publishedLast7Days'] as num).toInt(),
  commentsLast7Days: (json['commentsLast7Days'] as num).toInt(),
  pinned: (json['pinned'] as num).toInt(),
  reportedAnnouncements: (json['reportedAnnouncements'] as num).toInt(),
  commentsToModerate: (json['commentsToModerate'] as num).toInt(),
  publishedLast7DaysByRole: Map<String, int>.from(
    json['publishedLast7DaysByRole'] as Map,
  ),
);

Map<String, dynamic> _$AnnouncementStatsResponseToJson(
  AnnouncementStatsResponse instance,
) => <String, dynamic>{
  'online': instance.online,
  'publishedLast7Days': instance.publishedLast7Days,
  'commentsLast7Days': instance.commentsLast7Days,
  'pinned': instance.pinned,
  'reportedAnnouncements': instance.reportedAnnouncements,
  'commentsToModerate': instance.commentsToModerate,
  'publishedLast7DaysByRole': instance.publishedLast7DaysByRole,
};
