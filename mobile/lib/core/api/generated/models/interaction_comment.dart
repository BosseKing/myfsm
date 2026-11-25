// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'comment_deleted_by.dart';
import 'interaction_author.dart';
import 'interaction_comment_status.dart';

part 'interaction_comment.g.dart';

@JsonSerializable()
class InteractionComment {
  const InteractionComment({
    required this.id,
    required this.parentId,
    required this.author,
    required this.body,
    required this.status,
    required this.createdAt,
    required this.editedAt,
    required this.isMine,
    required this.canDelete,
    required this.canReport,
    required this.reportedByMe,
    required this.canModerate,
    required this.reportCount,
    this.deletedBy,
    this.removalReason,
  });
  
  factory InteractionComment.fromJson(Map<String, Object?> json) => _$InteractionCommentFromJson(json);
  
  final String id;
  final String? parentId;
  final InteractionAuthor author;
  final String? body;
  final InteractionCommentStatus status;
  final DateTime createdAt;
  final DateTime? editedAt;
  final bool isMine;
  final bool canDelete;
  final bool canReport;
  final bool reportedByMe;
  final bool canModerate;
  final int reportCount;
  final CommentDeletedBy? deletedBy;
  final String? removalReason;

  Map<String, Object?> toJson() => _$InteractionCommentToJson(this);
}
