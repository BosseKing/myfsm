// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'create_resource_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CreateResourceRequest _$CreateResourceRequestFromJson(
  Map<String, dynamic> json,
) => CreateResourceRequest(
  fileId: json['fileId'] as String,
  program: json['program'] as String,
  level: (json['level'] as num).toInt(),
  subjectKey: json['subjectKey'] as String,
  type: ResourceType.fromJson(json['type']),
  examYear: (json['examYear'] as num?)?.toInt(),
  examSession: json['examSession'] == null
      ? null
      : ExamSession.fromJson(json['examSession']),
  title: json['title'] as String,
  description: json['description'] as String?,
  anonymous: json['anonymous'] as bool,
  acceptRules: json['acceptRules'] as bool,
);

Map<String, dynamic> _$CreateResourceRequestToJson(
  CreateResourceRequest instance,
) => <String, dynamic>{
  'fileId': instance.fileId,
  'program': instance.program,
  'level': instance.level,
  'subjectKey': instance.subjectKey,
  'type': instance.type,
  'examYear': instance.examYear,
  'examSession': instance.examSession,
  'title': instance.title,
  'description': instance.description,
  'anonymous': instance.anonymous,
  'acceptRules': instance.acceptRules,
};
