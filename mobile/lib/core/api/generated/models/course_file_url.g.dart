// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_file_url.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseFileUrl _$CourseFileUrlFromJson(Map<String, dynamic> json) =>
    CourseFileUrl(
      url: json['url'] as String,
      fileName: json['fileName'] as String,
      expiresAt: DateTime.parse(json['expiresAt'] as String),
    );

Map<String, dynamic> _$CourseFileUrlToJson(CourseFileUrl instance) =>
    <String, dynamic>{
      'url': instance.url,
      'fileName': instance.fileName,
      'expiresAt': instance.expiresAt.toIso8601String(),
    };
