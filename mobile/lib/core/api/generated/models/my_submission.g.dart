// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'my_submission.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MySubmission _$MySubmissionFromJson(Map<String, dynamic> json) => MySubmission(
  status: SubmissionStatus.fromJson(json['status']),
  effectiveDue: DateTime.parse(json['effectiveDue'] as String),
  canSubmit: json['canSubmit'] as bool,
  cannotSubmitReason: json['cannotSubmitReason'] as String?,
  submissionId: json['submissionId'] as String?,
  versions: (json['versions'] as List<dynamic>)
      .map((e) => VersionDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  grade: json['grade'] == null
      ? null
      : GradeView.fromJson(json['grade'] as Map<String, dynamic>),
  group: json['group'] == null
      ? null
      : StudentGroupDto.fromJson(json['group'] as Map<String, dynamic>),
  readOnly: json['readOnly'] as bool,
);

Map<String, dynamic> _$MySubmissionToJson(MySubmission instance) =>
    <String, dynamic>{
      'status': instance.status,
      'effectiveDue': instance.effectiveDue.toIso8601String(),
      'canSubmit': instance.canSubmit,
      'cannotSubmitReason': instance.cannotSubmitReason,
      'submissionId': instance.submissionId,
      'versions': instance.versions,
      'grade': instance.grade,
      'group': instance.group,
      'readOnly': instance.readOnly,
    };
