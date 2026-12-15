// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_file_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseFileDto _$CourseFileDtoFromJson(Map<String, dynamic> json) =>
    CourseFileDto(
      id: json['id'] as String,
      name: json['name'] as String,
      kind: FileKind.fromJson(json['kind']),
      sizeBytes: (json['sizeBytes'] as num).toInt(),
      sha256: json['sha256'] as String,
      kept: json['kept'] as bool,
      previewable: json['previewable'] as bool,
    );

Map<String, dynamic> _$CourseFileDtoToJson(CourseFileDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'name': instance.name,
      'kind': instance.kind,
      'sizeBytes': instance.sizeBytes,
      'sha256': instance.sha256,
      'kept': instance.kept,
      'previewable': instance.previewable,
    };
