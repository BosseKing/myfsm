// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'interaction_comment.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InteractionComment _$InteractionCommentFromJson(Map<String, dynamic> json) =>
    InteractionComment(
      id: json['id'] as String,
      parentId: json['parentId'] as String?,
      author: InteractionAuthor.fromJson(
        json['author'] as Map<String, dynamic>,
      ),
      body: json['body'] as String?,
      status: InteractionCommentStatus.fromJson(json['status']),
      createdAt: DateTime.parse(json['createdAt'] as String),
      editedAt: json['editedAt'] == null
          ? null
          : DateTime.parse(json['editedAt'] as String),
      isMine: json['isMine'] as bool,
      canDelete: json['canDelete'] as bool,
      canReport: json['canReport'] as bool,
      reportedByMe: json['reportedByMe'] as bool,
      canModerate: json['canModerate'] as bool,
      reportCount: (json['reportCount'] as num).toInt(),
      deletedBy: json['deletedBy'] == null
          ? null
          : CommentDeletedBy.fromJson(json['deletedBy']),
      removalReason: json['removalReason'] as String?,
    );

Map<String, dynamic> _$InteractionCommentToJson(InteractionComment instance) =>
    <String, dynamic>{
      'id': instance.id,
      'parentId': instance.parentId,
      'author': instance.author,
      'body': instance.body,
      'status': instance.status,
      'createdAt': instance.createdAt.toIso8601String(),
      'editedAt': instance.editedAt?.toIso8601String(),
      'isMine': instance.isMine,
      'canDelete': instance.canDelete,
      'canReport': instance.canReport,
      'reportedByMe': instance.reportedByMe,
      'canModerate': instance.canModerate,
      'reportCount': instance.reportCount,
      'deletedBy': instance.deletedBy,
      'removalReason': instance.removalReason,
    };
