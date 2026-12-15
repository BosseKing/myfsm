// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'course_post_request.g.dart';

@JsonSerializable()
class CoursePostRequest {
  const CoursePostRequest({
    required this.body,
  });
  
  factory CoursePostRequest.fromJson(Map<String, Object?> json) => _$CoursePostRequestFromJson(json);
  
  final String body;

  Map<String, Object?> toJson() => _$CoursePostRequestToJson(this);
}
