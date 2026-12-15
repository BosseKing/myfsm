// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_storage.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseStorage _$CourseStorageFromJson(Map<String, dynamic> json) =>
    CourseStorage(
      courseId: json['courseId'] as String,
      title: json['title'] as String,
      bytes: (json['bytes'] as num).toInt(),
      ratio: (json['ratio'] as num).toDouble(),
    );

Map<String, dynamic> _$CourseStorageToJson(CourseStorage instance) =>
    <String, dynamic>{
      'courseId': instance.courseId,
      'title': instance.title,
      'bytes': instance.bytes,
      'ratio': instance.ratio,
    };
