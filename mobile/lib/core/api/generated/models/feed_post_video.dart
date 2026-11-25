// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'feed_post_video.g.dart';

/// Source : « YouTube », « Facebook » (lien, lecteur chargé au clic) ou « Fichier » (vidéo envoyée, recompressée).///
/// Ref : identifiant YouTube ou adresse Facebook. Url : MP4 signé (Fichier). ThumbnailUrl : vignette (YouTube, Fichier).
@JsonSerializable()
class FeedPostVideo {
  const FeedPostVideo({
    required this.source,
    required this.ref,
    required this.url,
    required this.thumbnailUrl,
    required this.durationSeconds,
  });
  
  factory FeedPostVideo.fromJson(Map<String, Object?> json) => _$FeedPostVideoFromJson(json);
  
  final String source;
  final String? ref;
  final String? url;
  final String? thumbnailUrl;
  final int? durationSeconds;

  Map<String, Object?> toJson() => _$FeedPostVideoToJson(this);
}
