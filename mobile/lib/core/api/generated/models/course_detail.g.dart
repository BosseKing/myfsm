// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'course_detail.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CourseDetail _$CourseDetailFromJson(Map<String, dynamic> json) => CourseDetail(
  summary: CourseSummary.fromJson(json['summary'] as Map<String, dynamic>),
  description: json['description'] as String?,
  subjectKey: json['subjectKey'] as String,
  accessCode: json['accessCode'] as String?,
  isTeacher: json['isTeacher'] as bool,
  isOwner: json['isOwner'] as bool,
  canEdit: json['canEdit'] as bool,
  teacherList: (json['teacherList'] as List<dynamic>)
      .map((e) => CourseTeacherDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  classList: (json['classList'] as List<dynamic>)
      .map((e) => ClassRef.fromJson(e as Map<String, dynamic>))
      .toList(),
  storageBytes: (json['storageBytes'] as num?)?.toInt(),
  storageQuotaBytes: (json['storageQuotaBytes'] as num).toInt(),
);

Map<String, dynamic> _$CourseDetailToJson(CourseDetail instance) =>
    <String, dynamic>{
      'summary': instance.summary,
      'description': instance.description,
      'subjectKey': instance.subjectKey,
      'accessCode': instance.accessCode,
      'isTeacher': instance.isTeacher,
      'isOwner': instance.isOwner,
      'canEdit': instance.canEdit,
      'teacherList': instance.teacherList,
      'classList': instance.classList,
      'storageBytes': instance.storageBytes,
      'storageQuotaBytes': instance.storageQuotaBytes,
    };
