// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'uploaded_file_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UploadedFileResponse _$UploadedFileResponseFromJson(
  Map<String, dynamic> json,
) => UploadedFileResponse(
  fileId: json['fileId'] as String,
  kind: FileKind.fromJson(json['kind']),
  sizeBytes: (json['sizeBytes'] as num).toInt(),
  pageCount: (json['pageCount'] as num?)?.toInt(),
  existingResources: (json['existingResources'] as List<dynamic>)
      .map((e) => ResourceListItem.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$UploadedFileResponseToJson(
  UploadedFileResponse instance,
) => <String, dynamic>{
  'fileId': instance.fileId,
  'kind': instance.kind,
  'sizeBytes': instance.sizeBytes,
  'pageCount': instance.pageCount,
  'existingResources': instance.existingResources,
};
