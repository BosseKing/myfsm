// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'course_storage.g.dart';

@JsonSerializable()
class CourseStorage {
  const CourseStorage({
    required this.courseId,
    required this.title,
    required this.bytes,
    required this.ratio,
  });
  
  factory CourseStorage.fromJson(Map<String, Object?> json) => _$CourseStorageFromJson(json);
  
  final String courseId;
  final String title;
  final int bytes;
  final double ratio;

  Map<String, Object?> toJson() => _$CourseStorageToJson(this);
}
