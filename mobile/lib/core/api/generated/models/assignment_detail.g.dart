// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'assignment_detail.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AssignmentDetail _$AssignmentDetailFromJson(Map<String, dynamic> json) =>
    AssignmentDetail(
      summary: AssignmentSummary.fromJson(
        json['summary'] as Map<String, dynamic>,
      ),
      statement: json['statement'] as String,
      attachments: (json['attachments'] as List<dynamic>)
          .map((e) => CourseFileDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      formation: GroupFormation.fromJson(json['formation']),
      groupMin: (json['groupMin'] as num).toInt(),
      groupMax: (json['groupMax'] as num).toInt(),
      groupsLockAt: json['groupsLockAt'] == null
          ? null
          : DateTime.parse(json['groupsLockAt'] as String),
      showAverage: json['showAverage'] as bool,
      isTeacher: json['isTeacher'] as bool,
      canEdit: json['canEdit'] as bool,
    );

Map<String, dynamic> _$AssignmentDetailToJson(AssignmentDetail instance) =>
    <String, dynamic>{
      'summary': instance.summary,
      'statement': instance.statement,
      'attachments': instance.attachments,
      'formation': instance.formation,
      'groupMin': instance.groupMin,
      'groupMax': instance.groupMax,
      'groupsLockAt': instance.groupsLockAt?.toIso8601String(),
      'showAverage': instance.showAverage,
      'isTeacher': instance.isTeacher,
      'canEdit': instance.canEdit,
    };
