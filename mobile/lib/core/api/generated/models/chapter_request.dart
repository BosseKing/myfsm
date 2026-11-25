// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'chapter_request.g.dart';

@JsonSerializable()
class ChapterRequest {
  const ChapterRequest({
    required this.title,
  });
  
  factory ChapterRequest.fromJson(Map<String, Object?> json) => _$ChapterRequestFromJson(json);
  
  final String title;

  Map<String, Object?> toJson() => _$ChapterRequestToJson(this);
}
