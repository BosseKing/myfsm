// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'interaction_thread.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InteractionThread _$InteractionThreadFromJson(Map<String, dynamic> json) =>
    InteractionThread(
      content: ContentRef.fromJson(json['content'] as Map<String, dynamic>),
      canComment: json['canComment'] as bool,
      canModerate: json['canModerate'] as bool,
      count: (json['count'] as num).toInt(),
      comments: (json['comments'] as List<dynamic>)
          .map((e) => InteractionComment.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$InteractionThreadToJson(InteractionThread instance) =>
    <String, dynamic>{
      'content': instance.content,
      'canComment': instance.canComment,
      'canModerate': instance.canModerate,
      'count': instance.count,
      'comments': instance.comments,
    };
