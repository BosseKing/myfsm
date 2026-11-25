// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_post_video.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedPostVideo _$FeedPostVideoFromJson(Map<String, dynamic> json) =>
    FeedPostVideo(
      source: json['source'] as String,
      ref: json['ref'] as String?,
      url: json['url'] as String?,
      thumbnailUrl: json['thumbnailUrl'] as String?,
      durationSeconds: (json['durationSeconds'] as num?)?.toInt(),
    );

Map<String, dynamic> _$FeedPostVideoToJson(FeedPostVideo instance) =>
    <String, dynamic>{
      'source': instance.source,
      'ref': instance.ref,
      'url': instance.url,
      'thumbnailUrl': instance.thumbnailUrl,
      'durationSeconds': instance.durationSeconds,
    };
