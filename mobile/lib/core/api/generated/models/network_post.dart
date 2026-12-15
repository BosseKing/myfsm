// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'network_author.dart';
import 'network_image.dart';
import 'network_post_status.dart';
import 'network_video.dart';
import 'network_visibility.dart';
import 'resource_link.dart';

part 'network_post.g.dart';

/// Publication personnelle, prête à afficher (fil, profil, page de la publication).
@JsonSerializable()
class NetworkPost {
  const NetworkPost({
    required this.id,
    required this.author,
    required this.body,
    required this.visibility,
    required this.images,
    required this.video,
    required this.likeCount,
    required this.likedByMe,
    required this.commentCount,
    required this.commentsEnabled,
    required this.status,
    required this.isMine,
    required this.reportedByMe,
    required this.createdAt,
    required this.editedAt,
    required this.isNew,
    required this.resources,
  });
  
  factory NetworkPost.fromJson(Map<String, Object?> json) => _$NetworkPostFromJson(json);
  
  final String id;
  final NetworkAuthor author;
  final String body;
  final NetworkVisibility visibility;
  final List<NetworkImage> images;
  final NetworkVideo? video;
  final int likeCount;
  final bool likedByMe;
  final int commentCount;
  final bool commentsEnabled;
  final NetworkPostStatus status;
  final bool isMine;
  final bool reportedByMe;
  final DateTime createdAt;
  final DateTime? editedAt;
  final bool isNew;
  final List<ResourceLink> resources;

  Map<String, Object?> toJson() => _$NetworkPostToJson(this);
}
