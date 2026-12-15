// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'submission_row.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SubmissionRow _$SubmissionRowFromJson(Map<String, dynamic> json) =>
    SubmissionRow(
      key: json['key'] as String,
      userId: json['userId'] as String?,
      groupId: json['groupId'] as String?,
      name: json['name'] as String,
      className: json['className'] as String?,
      status: SubmissionStatus.fromJson(json['status']),
      effectiveDue: DateTime.parse(json['effectiveDue'] as String),
      lastSubmittedAt: json['lastSubmittedAt'] == null
          ? null
          : DateTime.parse(json['lastSubmittedAt'] as String),
      versionCount: (json['versionCount'] as num).toInt(),
      submissionId: json['submissionId'] as String?,
      leftCourse: json['leftCourse'] as bool,
      grades: (json['grades'] as List<dynamic>)
          .map((e) => GradeRowDto.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$SubmissionRowToJson(SubmissionRow instance) =>
    <String, dynamic>{
      'key': instance.key,
      'userId': instance.userId,
      'groupId': instance.groupId,
      'name': instance.name,
      'className': instance.className,
      'status': instance.status,
      'effectiveDue': instance.effectiveDue.toIso8601String(),
      'lastSubmittedAt': instance.lastSubmittedAt?.toIso8601String(),
      'versionCount': instance.versionCount,
      'submissionId': instance.submissionId,
      'leftCourse': instance.leftCourse,
      'grades': instance.grades,
    };
