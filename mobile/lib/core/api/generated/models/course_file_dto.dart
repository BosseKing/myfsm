// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'file_kind.dart';

part 'course_file_dto.g.dart';

@JsonSerializable()
class CourseFileDto {
  const CourseFileDto({
    required this.id,
    required this.name,
    required this.kind,
    required this.sizeBytes,
    required this.sha256,
    required this.kept,
    required this.previewable,
  });
  
  factory CourseFileDto.fromJson(Map<String, Object?> json) => _$CourseFileDtoFromJson(json);
  
  final String id;
  final String name;
  final FileKind kind;
  final int sizeBytes;
  final String sha256;
  final bool kept;
  final bool previewable;

  Map<String, Object?> toJson() => _$CourseFileDtoToJson(this);
}
