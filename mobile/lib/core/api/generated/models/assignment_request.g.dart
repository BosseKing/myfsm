// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'assignment_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AssignmentRequest _$AssignmentRequestFromJson(Map<String, dynamic> json) =>
    AssignmentRequest(
      title: json['title'] as String,
      statement: json['statement'] as String,
      due: json['due'] as String,
      maxPoints: (json['maxPoints'] as num).toDouble(),
      mode: SubmissionMode.fromJson(json['mode']),
      groupMin: (json['groupMin'] as num?)?.toInt(),
      groupMax: (json['groupMax'] as num?)?.toInt(),
      formation: json['formation'] == null
          ? null
          : GroupFormation.fromJson(json['formation']),
      groupsLock: json['groupsLock'] as String?,
      latePolicy: LatePolicy.fromJson(json['latePolicy']),
      showAverage: json['showAverage'] as bool,
      attachmentIds: (json['attachmentIds'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$AssignmentRequestToJson(AssignmentRequest instance) =>
    <String, dynamic>{
      'title': instance.title,
      'statement': instance.statement,
      'due': instance.due,
      'maxPoints': instance.maxPoints,
      'mode': instance.mode,
      'groupMin': instance.groupMin,
      'groupMax': instance.groupMax,
      'formation': instance.formation,
      'groupsLock': instance.groupsLock,
      'latePolicy': instance.latePolicy,
      'showAverage': instance.showAverage,
      'attachmentIds': instance.attachmentIds,
    };
