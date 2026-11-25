// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedItem _$FeedItemFromJson(Map<String, dynamic> json) => FeedItem(
  type: FeedItemType.fromJson(json['type']),
  at: DateTime.parse(json['at'] as String),
  isNew: json['isNew'] as bool,
  announcement: json['announcement'] == null
      ? null
      : AnnouncementSummary.fromJson(
          json['announcement'] as Map<String, dynamic>,
        ),
  resources: json['resources'] == null
      ? null
      : ResourceGroupDto.fromJson(json['resources'] as Map<String, dynamic>),
  post: json['post'] == null
      ? null
      : FeedPost.fromJson(json['post'] as Map<String, dynamic>),
  networkPost: json['networkPost'] == null
      ? null
      : NetworkPost.fromJson(json['networkPost'] as Map<String, dynamic>),
);

Map<String, dynamic> _$FeedItemToJson(FeedItem instance) => <String, dynamic>{
  'type': instance.type,
  'at': instance.at.toIso8601String(),
  'isNew': instance.isNew,
  'announcement': instance.announcement,
  'resources': instance.resources,
  'post': instance.post,
  'networkPost': instance.networkPost,
};
