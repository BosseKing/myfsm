// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'file_kind.dart';

part 'attachment_dto.g.dart';

@JsonSerializable()
class AttachmentDto {
  const AttachmentDto({
    required this.id,
    required this.name,
    required this.kind,
    required this.sizeBytes,
    required this.pageCount,
    required this.previewable,
  });
  
  factory AttachmentDto.fromJson(Map<String, Object?> json) => _$AttachmentDtoFromJson(json);
  
  final String id;
  final String name;
  final FileKind kind;
  final int sizeBytes;
  final int? pageCount;
  final bool previewable;

  Map<String, Object?> toJson() => _$AttachmentDtoToJson(this);
}
