// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_category.dart';

part 'revision_dto.g.dart';

@JsonSerializable()
class RevisionDto {
  const RevisionDto({
    required this.title,
    required this.body,
    required this.category,
    required this.publishedAt,
    required this.replacedAt,
  });
  
  factory RevisionDto.fromJson(Map<String, Object?> json) => _$RevisionDtoFromJson(json);
  
  final String title;
  final String body;
  final AnnouncementCategory category;
  final DateTime publishedAt;
  final DateTime replacedAt;

  Map<String, Object?> toJson() => _$RevisionDtoToJson(this);
}
