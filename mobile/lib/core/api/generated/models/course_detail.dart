// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'class_ref.dart';
import 'course_summary.dart';
import 'course_teacher_dto.dart';

part 'course_detail.g.dart';

@JsonSerializable()
class CourseDetail {
  const CourseDetail({
    required this.summary,
    required this.description,
    required this.subjectKey,
    required this.accessCode,
    required this.isTeacher,
    required this.isOwner,
    required this.canEdit,
    required this.teacherList,
    required this.classList,
    required this.storageBytes,
    required this.storageQuotaBytes,
  });
  
  factory CourseDetail.fromJson(Map<String, Object?> json) => _$CourseDetailFromJson(json);
  
  final CourseSummary summary;
  final String? description;
  final String subjectKey;
  final String? accessCode;
  final bool isTeacher;
  final bool isOwner;
  final bool canEdit;
  final List<CourseTeacherDto> teacherList;
  final List<ClassRef> classList;
  final int? storageBytes;
  final int storageQuotaBytes;

  Map<String, Object?> toJson() => _$CourseDetailToJson(this);
}
