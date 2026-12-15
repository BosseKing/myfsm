// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'content_ref.dart';

part 'new_comment_request.g.dart';

@JsonSerializable()
class NewCommentRequest {
  const NewCommentRequest({
    required this.content,
    required this.body,
    required this.parentId,
  });
  
  factory NewCommentRequest.fromJson(Map<String, Object?> json) => _$NewCommentRequestFromJson(json);
  
  final ContentRef content;
  final String body;
  final String? parentId;

  Map<String, Object?> toJson() => _$NewCommentRequestToJson(this);
}
