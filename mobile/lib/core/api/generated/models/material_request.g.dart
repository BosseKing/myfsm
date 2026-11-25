// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'material_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MaterialRequest _$MaterialRequestFromJson(Map<String, dynamic> json) =>
    MaterialRequest(
      chapterId: json['chapterId'] as String,
      kind: MaterialKind.fromJson(json['kind']),
      title: json['title'] as String,
      body: json['body'] as String?,
      url: json['url'] as String?,
      fileId: json['fileId'] as String?,
    );

Map<String, dynamic> _$MaterialRequestToJson(MaterialRequest instance) =>
    <String, dynamic>{
      'chapterId': instance.chapterId,
      'kind': instance.kind,
      'title': instance.title,
      'body': instance.body,
      'url': instance.url,
      'fileId': instance.fileId,
    };
