// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'file_url_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

FileUrlResponse _$FileUrlResponseFromJson(Map<String, dynamic> json) =>
    FileUrlResponse(
      url: json['url'] as String,
      fileName: json['fileName'] as String,
      contentType: json['contentType'] as String,
      expiresAt: DateTime.parse(json['expiresAt'] as String),
    );

Map<String, dynamic> _$FileUrlResponseToJson(FileUrlResponse instance) =>
    <String, dynamic>{
      'url': instance.url,
      'fileName': instance.fileName,
      'contentType': instance.contentType,
      'expiresAt': instance.expiresAt.toIso8601String(),
    };
