// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'feed_post_event.dart';
import 'feed_post_image.dart';
import 'feed_post_video.dart';
import 'resource_link.dart';

part 'feed_post.g.dart';

/// Publication d'un club ou d'un groupe, prête à afficher (fil d'accueil, page du club ou du groupe).///
/// CommunityKind : « Club » ou « Groupe ». Kind : « Texte » ou « Evenement ». Les URL d'images et de vidéos.///
/// sont signées et valables 30 minutes.
@JsonSerializable()
class FeedPost {
  const FeedPost({
    required this.id,
    required this.communityId,
    required this.communityKind,
    required this.communityName,
    required this.communitySlug,
    required this.communityImageUrl,
    required this.authorName,
    required this.kind,
    required this.body,
    required this.images,
    required this.video,
    required this.event,
    required this.commentCount,
    required this.createdAt,
    required this.editedAt,
    required this.isNew,
    required this.resources,
  });
  
  factory FeedPost.fromJson(Map<String, Object?> json) => _$FeedPostFromJson(json);
  
  final String id;
  final String communityId;
  final String communityKind;
  final String communityName;
  final String communitySlug;
  final String? communityImageUrl;
  final String authorName;
  final String kind;
  final String body;
  final List<FeedPostImage> images;
  final FeedPostVideo? video;
  final FeedPostEvent? event;
  final int commentCount;
  final DateTime createdAt;
  final DateTime? editedAt;
  final bool isNew;
  final List<ResourceLink> resources;

  Map<String, Object?> toJson() => _$FeedPostToJson(this);
}
