// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_people.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CoursePeople _$CoursePeopleFromJson(Map<String, dynamic> json) => CoursePeople(
  teachers: (json['teachers'] as List<dynamic>)
      .map((e) => CourseTeacherDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  students: (json['students'] as List<dynamic>)
      .map((e) => CourseStudentDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  requests: (json['requests'] as List<dynamic>)
      .map((e) => CourseStudentDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  removed: (json['removed'] as List<dynamic>)
      .map((e) => CourseStudentDto.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$CoursePeopleToJson(CoursePeople instance) =>
    <String, dynamic>{
      'teachers': instance.teachers,
      'students': instance.students,
      'requests': instance.requests,
      'removed': instance.removed,
    };
