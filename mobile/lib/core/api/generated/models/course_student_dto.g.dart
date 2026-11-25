// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_student_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseStudentDto _$CourseStudentDtoFromJson(Map<String, dynamic> json) =>
    CourseStudentDto(
      userId: json['userId'] as String,
      name: json['name'] as String,
      className: json['className'] as String?,
      origin: MemberSource.fromJson(json['origin']),
      since: json['since'] == null
          ? null
          : DateTime.parse(json['since'] as String),
    );

Map<String, dynamic> _$CourseStudentDtoToJson(CourseStudentDto instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'className': instance.className,
      'origin': instance.origin,
      'since': instance.since?.toIso8601String(),
    };
