// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'uploaded_attachment_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UploadedAttachmentResponse _$UploadedAttachmentResponseFromJson(
  Map<String, dynamic> json,
) => UploadedAttachmentResponse(
  fileId: json['fileId'] as String,
  name: json['name'] as String,
  kind: FileKind.fromJson(json['kind']),
  sizeBytes: (json['sizeBytes'] as num).toInt(),
  pageCount: (json['pageCount'] as num?)?.toInt(),
);

Map<String, dynamic> _$UploadedAttachmentResponseToJson(
  UploadedAttachmentResponse instance,
) => <String, dynamic>{
  'fileId': instance.fileId,
  'name': instance.name,
  'kind': instance.kind,
  'sizeBytes': instance.sizeBytes,
  'pageCount': instance.pageCount,
};
