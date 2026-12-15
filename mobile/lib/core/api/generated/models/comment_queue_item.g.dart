// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'comment_queue_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommentQueueItem _$CommentQueueItemFromJson(Map<String, dynamic> json) =>
    CommentQueueItem(
      comment: InteractionComment.fromJson(
        json['comment'] as Map<String, dynamic>,
      ),
      content: ContentRef.fromJson(json['content'] as Map<String, dynamic>),
      contentLabel: json['contentLabel'] as String?,
      reasons: Map<String, int>.from(json['reasons'] as Map),
      reportComments: (json['reportComments'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      priority: json['priority'] as bool? ?? false,
      scope: json['scope'] as String?,
    );

Map<String, dynamic> _$CommentQueueItemToJson(CommentQueueItem instance) =>
    <String, dynamic>{
      'comment': instance.comment,
      'content': instance.content,
      'contentLabel': instance.contentLabel,
      'reasons': instance.reasons,
      'reportComments': instance.reportComments,
      'scope': instance.scope,
      'priority': instance.priority,
    };
