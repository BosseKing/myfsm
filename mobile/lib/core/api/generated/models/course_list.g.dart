// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_list.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseList _$CourseListFromJson(Map<String, dynamic> json) => CourseList(
  active: (json['active'] as List<dynamic>)
      .map((e) => CourseSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
  archived: (json['archived'] as List<dynamic>)
      .map((e) => CourseSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
  former: (json['former'] as List<dynamic>)
      .map((e) => CourseSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$CourseListToJson(CourseList instance) =>
    <String, dynamic>{
      'active': instance.active,
      'archived': instance.archived,
      'former': instance.former,
    };
