// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'content_ref.dart';
import 'interaction_comment.dart';

part 'comment_queue_item.g.dart';

@JsonSerializable()
class CommentQueueItem {
  const CommentQueueItem({
    required this.comment,
    required this.content,
    required this.contentLabel,
    required this.reasons,
    required this.reportComments,
    this.priority = false,
    this.scope,
  });
  
  factory CommentQueueItem.fromJson(Map<String, Object?> json) => _$CommentQueueItemFromJson(json);
  
  final InteractionComment comment;
  final ContentRef content;
  final String? contentLabel;
  final Map<String, int> reasons;
  final List<String> reportComments;
  final String? scope;
  final bool priority;

  Map<String, Object?> toJson() => _$CommentQueueItemToJson(this);
}
