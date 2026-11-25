// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseRequest _$CourseRequestFromJson(Map<String, dynamic> json) =>
    CourseRequest(
      title: json['title'] as String,
      description: json['description'] as String?,
      subjectKey: json['subjectKey'] as String,
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      semester: Semester.fromJson(json['semester']),
      classIds: (json['classIds'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$CourseRequestToJson(CourseRequest instance) =>
    <String, dynamic>{
      'title': instance.title,
      'description': instance.description,
      'subjectKey': instance.subjectKey,
      'program': instance.program,
      'level': instance.level,
      'semester': instance.semester,
      'classIds': instance.classIds,
    };
