// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'comments_enabled_request.g.dart';

@JsonSerializable()
class CommentsEnabledRequest {
  const CommentsEnabledRequest({
    required this.enabled,
  });
  
  factory CommentsEnabledRequest.fromJson(Map<String, Object?> json) => _$CommentsEnabledRequestFromJson(json);
  
  final bool enabled;

  Map<String, Object?> toJson() => _$CommentsEnabledRequestToJson(this);
}
