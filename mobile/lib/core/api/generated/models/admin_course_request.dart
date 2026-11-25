// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_request.dart';

part 'admin_course_request.g.dart';

@JsonSerializable()
class AdminCourseRequest {
  const AdminCourseRequest({
    required this.teacherId,
    required this.course,
  });
  
  factory AdminCourseRequest.fromJson(Map<String, Object?> json) => _$AdminCourseRequestFromJson(json);
  
  final String teacherId;
  final CourseRequest course;

  Map<String, Object?> toJson() => _$AdminCourseRequestToJson(this);
}
