// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'material_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MaterialDto _$MaterialDtoFromJson(Map<String, dynamic> json) => MaterialDto(
  id: json['id'] as String,
  chapterId: json['chapterId'] as String,
  kind: MaterialKind.fromJson(json['kind']),
  title: json['title'] as String,
  body: json['body'] as String?,
  url: json['url'] as String?,
  file: json['file'] == null
      ? null
      : CourseFileDto.fromJson(json['file'] as Map<String, dynamic>),
  createdAt: DateTime.parse(json['createdAt'] as String),
);

Map<String, dynamic> _$MaterialDtoToJson(MaterialDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'chapterId': instance.chapterId,
      'kind': instance.kind,
      'title': instance.title,
      'body': instance.body,
      'url': instance.url,
      'file': instance.file,
      'createdAt': instance.createdAt.toIso8601String(),
    };
