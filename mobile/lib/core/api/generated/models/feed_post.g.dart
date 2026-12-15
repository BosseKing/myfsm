// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_post.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedPost _$FeedPostFromJson(Map<String, dynamic> json) => FeedPost(
  id: json['id'] as String,
  communityId: json['communityId'] as String,
  communityKind: json['communityKind'] as String,
  communityName: json['communityName'] as String,
  communitySlug: json['communitySlug'] as String,
  communityImageUrl: json['communityImageUrl'] as String?,
  authorName: json['authorName'] as String,
  kind: json['kind'] as String,
  body: json['body'] as String,
  images: (json['images'] as List<dynamic>)
      .map((e) => FeedPostImage.fromJson(e as Map<String, dynamic>))
      .toList(),
  video: json['video'] == null
      ? null
      : FeedPostVideo.fromJson(json['video'] as Map<String, dynamic>),
  event: json['event'] == null
      ? null
      : FeedPostEvent.fromJson(json['event'] as Map<String, dynamic>),
  commentCount: (json['commentCount'] as num).toInt(),
  createdAt: DateTime.parse(json['createdAt'] as String),
  editedAt: json['editedAt'] == null
      ? null
      : DateTime.parse(json['editedAt'] as String),
  isNew: json['isNew'] as bool,
  resources: (json['resources'] as List<dynamic>)
      .map((e) => ResourceLink.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$FeedPostToJson(FeedPost instance) => <String, dynamic>{
  'id': instance.id,
  'communityId': instance.communityId,
  'communityKind': instance.communityKind,
  'communityName': instance.communityName,
  'communitySlug': instance.communitySlug,
  'communityImageUrl': instance.communityImageUrl,
  'authorName': instance.authorName,
  'kind': instance.kind,
  'body': instance.body,
  'images': instance.images,
  'video': instance.video,
  'event': instance.event,
  'commentCount': instance.commentCount,
  'createdAt': instance.createdAt.toIso8601String(),
  'editedAt': instance.editedAt?.toIso8601String(),
  'isNew': instance.isNew,
  'resources': instance.resources,
};
