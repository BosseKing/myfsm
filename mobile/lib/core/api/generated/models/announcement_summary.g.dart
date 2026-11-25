// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'announcement_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AnnouncementSummary _$AnnouncementSummaryFromJson(Map<String, dynamic> json) =>
    AnnouncementSummary(
      id: json['id'] as String,
      title: json['title'] as String,
      excerpt: json['excerpt'] as String,
      category: AnnouncementCategory.fromJson(json['category']),
      authorName: json['authorName'] as String,
      authorRole: AuthorRole.fromJson(json['authorRole']),
      targets: (json['targets'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      isImportant: json['isImportant'] as bool,
      isPinned: json['isPinned'] as bool,
      pinnedUntil: json['pinnedUntil'] == null
          ? null
          : DateTime.parse(json['pinnedUntil'] as String),
      expiresAt: json['expiresAt'] == null
          ? null
          : DateTime.parse(json['expiresAt'] as String),
      isExpired: json['isExpired'] as bool,
      createdAt: DateTime.parse(json['createdAt'] as String),
      editedAt: json['editedAt'] == null
          ? null
          : DateTime.parse(json['editedAt'] as String),
      attachmentCount: (json['attachmentCount'] as num).toInt(),
      commentCount: (json['commentCount'] as num).toInt(),
      status: AnnouncementStatus.fromJson(json['status']),
      isMine: json['isMine'] as bool,
      isNew: json['isNew'] as bool,
      lastCommentAt: json['lastCommentAt'] == null
          ? null
          : DateTime.parse(json['lastCommentAt'] as String),
    );

Map<String, dynamic> _$AnnouncementSummaryToJson(
  AnnouncementSummary instance,
) => <String, dynamic>{
  'id': instance.id,
  'title': instance.title,
  'excerpt': instance.excerpt,
  'category': instance.category,
  'authorName': instance.authorName,
  'authorRole': instance.authorRole,
  'targets': instance.targets,
  'isImportant': instance.isImportant,
  'isPinned': instance.isPinned,
  'pinnedUntil': instance.pinnedUntil?.toIso8601String(),
  'expiresAt': instance.expiresAt?.toIso8601String(),
  'isExpired': instance.isExpired,
  'createdAt': instance.createdAt.toIso8601String(),
  'editedAt': instance.editedAt?.toIso8601String(),
  'attachmentCount': instance.attachmentCount,
  'commentCount': instance.commentCount,
  'status': instance.status,
  'isMine': instance.isMine,
  'isNew': instance.isNew,
  'lastCommentAt': instance.lastCommentAt?.toIso8601String(),
};
