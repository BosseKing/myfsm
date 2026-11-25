// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'feed_post_image.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FeedPostImage _$FeedPostImageFromJson(Map<String, dynamic> json) =>
    FeedPostImage(
      id: json['id'] as String,
      url: json['url'] as String,
      width: (json['width'] as num?)?.toInt(),
      height: (json['height'] as num?)?.toInt(),
    );

Map<String, dynamic> _$FeedPostImageToJson(FeedPostImage instance) =>
    <String, dynamic>{
      'id': instance.id,
      'url': instance.url,
      'width': instance.width,
      'height': instance.height,
    };
