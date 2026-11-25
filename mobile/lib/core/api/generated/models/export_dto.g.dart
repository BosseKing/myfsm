// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'export_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ExportDto _$ExportDtoFromJson(Map<String, dynamic> json) => ExportDto(
  id: json['id'] as String,
  status: ExportStatus.fromJson(json['status']),
  fileCount: (json['fileCount'] as num).toInt(),
  sizeBytes: (json['sizeBytes'] as num).toInt(),
  url: json['url'] as String?,
  expiresAt: DateTime.parse(json['expiresAt'] as String),
  error: json['error'] as String?,
);

Map<String, dynamic> _$ExportDtoToJson(ExportDto instance) => <String, dynamic>{
  'id': instance.id,
  'status': instance.status,
  'fileCount': instance.fileCount,
  'sizeBytes': instance.sizeBytes,
  'url': instance.url,
  'expiresAt': instance.expiresAt.toIso8601String(),
  'error': instance.error,
};
