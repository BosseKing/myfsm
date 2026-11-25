// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseSummary _$CourseSummaryFromJson(Map<String, dynamic> json) =>
    CourseSummary(
      id: json['id'] as String,
      title: json['title'] as String,
      subjectName: json['subjectName'] as String,
      program: json['program'] as String,
      level: (json['level'] as num).toInt(),
      semester: Semester.fromJson(json['semester']),
      academicYear: json['academicYear'] as String,
      status: CourseStatus.fromJson(json['status']),
      myRole: json['myRole'] as String,
      teachers: (json['teachers'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      classes: (json['classes'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      toDo: (json['toDo'] as num).toInt(),
    );

Map<String, dynamic> _$CourseSummaryToJson(CourseSummary instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'subjectName': instance.subjectName,
      'program': instance.program,
      'level': instance.level,
      'semester': instance.semester,
      'academicYear': instance.academicYear,
      'status': instance.status,
      'myRole': instance.myRole,
      'teachers': instance.teachers,
      'classes': instance.classes,
      'toDo': instance.toDo,
    };
