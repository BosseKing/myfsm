// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'course_file_url.g.dart';

@JsonSerializable()
class CourseFileUrl {
  const CourseFileUrl({
    required this.url,
    required this.fileName,
    required this.expiresAt,
  });
  
  factory CourseFileUrl.fromJson(Map<String, Object?> json) => _$CourseFileUrlFromJson(json);
  
  final String url;
  final String fileName;
  final DateTime expiresAt;

  Map<String, Object?> toJson() => _$CourseFileUrlToJson(this);
}
