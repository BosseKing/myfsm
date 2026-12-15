// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'feed_post.dart';
import 'post_status.dart';
import 'video_state.dart';

part 'post_dto.g.dart';

/// Publication avec les droits de l'appelant. VideoState / ProcessingError : visibles par l'auteur.
@JsonSerializable()
class PostDto {
  const PostDto({
    required this.post,
    required this.status,
    required this.videoState,
    required this.processingError,
    required this.isMine,
    required this.canEdit,
    required this.canDelete,
    required this.canReport,
    required this.reportedByMe,
    required this.canModerate,
  });
  
  factory PostDto.fromJson(Map<String, Object?> json) => _$PostDtoFromJson(json);
  
  final FeedPost post;
  final PostStatus status;
  final VideoState? videoState;
  final String? processingError;
  final bool isMine;
  final bool canEdit;
  final bool canDelete;
  final bool canReport;
  final bool reportedByMe;
  final bool canModerate;

  Map<String, Object?> toJson() => _$PostDtoToJson(this);
}
