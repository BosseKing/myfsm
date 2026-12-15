// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'feed_post_image.g.dart';

@JsonSerializable()
class FeedPostImage {
  const FeedPostImage({
    required this.id,
    required this.url,
    required this.width,
    required this.height,
  });
  
  factory FeedPostImage.fromJson(Map<String, Object?> json) => _$FeedPostImageFromJson(json);
  
  final String id;
  final String url;
  final int? width;
  final int? height;

  Map<String, Object?> toJson() => _$FeedPostImageToJson(this);
}
