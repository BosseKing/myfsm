// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'person_ref.dart';

part 'course_post_dto.g.dart';

@JsonSerializable()
class CoursePostDto {
  const CoursePostDto({
    required this.id,
    required this.author,
    required this.body,
    required this.createdAt,
    required this.editedAt,
    required this.canEdit,
    required this.canComment,
  });
  
  factory CoursePostDto.fromJson(Map<String, Object?> json) => _$CoursePostDtoFromJson(json);
  
  final String id;
  final PersonRef author;
  final String body;
  final DateTime createdAt;
  final DateTime? editedAt;
  final bool canEdit;
  final bool canComment;

  Map<String, Object?> toJson() => _$CoursePostDtoToJson(this);
}
