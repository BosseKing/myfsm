// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'material_dto.dart';

part 'chapter_dto.g.dart';

@JsonSerializable()
class ChapterDto {
  const ChapterDto({
    required this.id,
    required this.title,
    required this.position,
    required this.materials,
  });
  
  factory ChapterDto.fromJson(Map<String, Object?> json) => _$ChapterDtoFromJson(json);
  
  final String id;
  final String title;
  final int position;
  final List<MaterialDto> materials;

  Map<String, Object?> toJson() => _$ChapterDtoToJson(this);
}
