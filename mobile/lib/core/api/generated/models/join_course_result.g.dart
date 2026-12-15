// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'join_course_result.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

JoinCourseResult _$JoinCourseResultFromJson(Map<String, dynamic> json) =>
    JoinCourseResult(
      courseId: json['courseId'] as String,
      title: json['title'] as String,
      status: MemberStatus.fromJson(json['status']),
    );

Map<String, dynamic> _$JoinCourseResultToJson(JoinCourseResult instance) =>
    <String, dynamic>{
      'courseId': instance.courseId,
      'title': instance.title,
      'status': instance.status,
    };
