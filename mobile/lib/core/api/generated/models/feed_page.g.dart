// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedPage _$FeedPageFromJson(Map<String, dynamic> json) => FeedPage(
  pinned: (json['pinned'] as List<dynamic>)
      .map((e) => AnnouncementSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
  items: (json['items'] as List<dynamic>)
      .map((e) => FeedItem.fromJson(e as Map<String, dynamic>))
      .toList(),
  nextCursor: json['nextCursor'] == null
      ? null
      : DateTime.parse(json['nextCursor'] as String),
  since: DateTime.parse(json['since'] as String),
  hasClass: json['hasClass'] as bool,
);

Map<String, dynamic> _$FeedPageToJson(FeedPage instance) => <String, dynamic>{
  'pinned': instance.pinned,
  'items': instance.items,
  'nextCursor': instance.nextCursor?.toIso8601String(),
  'since': instance.since.toIso8601String(),
  'hasClass': instance.hasClass,
};
