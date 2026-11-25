// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'admin_course_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AdminCourseRequest _$AdminCourseRequestFromJson(Map<String, dynamic> json) =>
    AdminCourseRequest(
      teacherId: json['teacherId'] as String,
      course: CourseRequest.fromJson(json['course'] as Map<String, dynamic>),
    );

Map<String, dynamic> _$AdminCourseRequestToJson(AdminCourseRequest instance) =>
    <String, dynamic>{
      'teacherId': instance.teacherId,
      'course': instance.course,
    };
