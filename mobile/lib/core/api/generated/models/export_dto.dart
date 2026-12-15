// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'export_status.dart';

part 'export_dto.g.dart';

@JsonSerializable()
class ExportDto {
  const ExportDto({
    required this.id,
    required this.status,
    required this.fileCount,
    required this.sizeBytes,
    required this.url,
    required this.expiresAt,
    required this.error,
  });
  
  factory ExportDto.fromJson(Map<String, Object?> json) => _$ExportDtoFromJson(json);
  
  final String id;
  final ExportStatus status;
  final int fileCount;
  final int sizeBytes;
  final String? url;
  final DateTime expiresAt;
  final String? error;

  Map<String, Object?> toJson() => _$ExportDtoToJson(this);
}
