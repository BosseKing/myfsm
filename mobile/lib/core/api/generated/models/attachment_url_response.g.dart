// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'attachment_url_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AttachmentUrlResponse _$AttachmentUrlResponseFromJson(
  Map<String, dynamic> json,
) => AttachmentUrlResponse(
  url: json['url'] as String,
  fileName: json['fileName'] as String,
  contentType: json['contentType'] as String,
  expiresAt: DateTime.parse(json['expiresAt'] as String),
);

Map<String, dynamic> _$AttachmentUrlResponseToJson(
  AttachmentUrlResponse instance,
) => <String, dynamic>{
  'url': instance.url,
  'fileName': instance.fileName,
  'contentType': instance.contentType,
  'expiresAt': instance.expiresAt.toIso8601String(),
};
