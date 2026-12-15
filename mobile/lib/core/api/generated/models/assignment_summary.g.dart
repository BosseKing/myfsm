// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'assignment_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AssignmentSummary _$AssignmentSummaryFromJson(Map<String, dynamic> json) =>
    AssignmentSummary(
      id: json['id'] as String,
      courseId: json['courseId'] as String,
      courseTitle: json['courseTitle'] as String,
      title: json['title'] as String,
      dueAt: DateTime.parse(json['dueAt'] as String),
      myDueAt: DateTime.parse(json['myDueAt'] as String),
      maxPoints: (json['maxPoints'] as num).toDouble(),
      mode: SubmissionMode.fromJson(json['mode']),
      latePolicy: LatePolicy.fromJson(json['latePolicy']),
      myStatus: json['myStatus'] == null
          ? null
          : SubmissionStatus.fromJson(json['myStatus']),
      submitted: (json['submitted'] as num?)?.toInt(),
      expected: (json['expected'] as num?)?.toInt(),
      toGrade: (json['toGrade'] as num?)?.toInt(),
    );

Map<String, dynamic> _$AssignmentSummaryToJson(AssignmentSummary instance) =>
    <String, dynamic>{
      'id': instance.id,
      'courseId': instance.courseId,
      'courseTitle': instance.courseTitle,
      'title': instance.title,
      'dueAt': instance.dueAt.toIso8601String(),
      'myDueAt': instance.myDueAt.toIso8601String(),
      'maxPoints': instance.maxPoints,
      'mode': instance.mode,
      'latePolicy': instance.latePolicy,
      'myStatus': instance.myStatus,
      'submitted': instance.submitted,
      'expected': instance.expected,
      'toGrade': instance.toGrade,
    };
