// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'content_ref.dart';
import 'interaction_comment.dart';

part 'interaction_thread.g.dart';

@JsonSerializable()
class InteractionThread {
  const InteractionThread({
    required this.content,
    required this.canComment,
    required this.canModerate,
    required this.count,
    required this.comments,
  });
  
  factory InteractionThread.fromJson(Map<String, Object?> json) => _$InteractionThreadFromJson(json);
  
  final ContentRef content;
  final bool canComment;
  final bool canModerate;
  final int count;
  final List<InteractionComment> comments;

  Map<String, Object?> toJson() => _$InteractionThreadToJson(this);
}
