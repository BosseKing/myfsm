// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'revision_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RevisionDto _$RevisionDtoFromJson(Map<String, dynamic> json) => RevisionDto(
  title: json['title'] as String,
  body: json['body'] as String,
  category: AnnouncementCategory.fromJson(json['category']),
  publishedAt: DateTime.parse(json['publishedAt'] as String),
  replacedAt: DateTime.parse(json['replacedAt'] as String),
);

Map<String, dynamic> _$RevisionDtoToJson(RevisionDto instance) =>
    <String, dynamic>{
      'title': instance.title,
      'body': instance.body,
      'category': instance.category,
      'publishedAt': instance.publishedAt.toIso8601String(),
      'replacedAt': instance.replacedAt.toIso8601String(),
    };
