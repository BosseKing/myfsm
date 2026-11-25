// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'attachment_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AttachmentDto _$AttachmentDtoFromJson(Map<String, dynamic> json) =>
    AttachmentDto(
      id: json['id'] as String,
      name: json['name'] as String,
      kind: FileKind.fromJson(json['kind']),
      sizeBytes: (json['sizeBytes'] as num).toInt(),
      pageCount: (json['pageCount'] as num?)?.toInt(),
      previewable: json['previewable'] as bool,
    );

Map<String, dynamic> _$AttachmentDtoToJson(AttachmentDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'name': instance.name,
      'kind': instance.kind,
      'sizeBytes': instance.sizeBytes,
      'pageCount': instance.pageCount,
      'previewable': instance.previewable,
    };
