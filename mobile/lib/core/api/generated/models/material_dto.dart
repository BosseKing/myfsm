// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'course_file_dto.dart';
import 'material_kind.dart';

part 'material_dto.g.dart';

@JsonSerializable()
class MaterialDto {
  const MaterialDto({
    required this.id,
    required this.chapterId,
    required this.kind,
    required this.title,
    required this.body,
    required this.url,
    required this.file,
    required this.createdAt,
  });
  
  factory MaterialDto.fromJson(Map<String, Object?> json) => _$MaterialDtoFromJson(json);
  
  final String id;
  final String chapterId;
  final MaterialKind kind;
  final String title;
  final String? body;
  final String? url;
  final CourseFileDto? file;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$MaterialDtoToJson(this);
}
