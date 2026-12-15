// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'new_comment_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NewCommentRequest _$NewCommentRequestFromJson(Map<String, dynamic> json) =>
    NewCommentRequest(
      content: ContentRef.fromJson(json['content'] as Map<String, dynamic>),
      body: json['body'] as String,
      parentId: json['parentId'] as String?,
    );

Map<String, dynamic> _$NewCommentRequestToJson(NewCommentRequest instance) =>
    <String, dynamic>{
      'content': instance.content,
      'body': instance.body,
      'parentId': instance.parentId,
    };
