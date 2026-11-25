// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'update_resource_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UpdateResourceRequest _$UpdateResourceRequestFromJson(
  Map<String, dynamic> json,
) => UpdateResourceRequest(
  subjectKey: json['subjectKey'] as String,
  type: ResourceType.fromJson(json['type']),
  examYear: (json['examYear'] as num?)?.toInt(),
  examSession: json['examSession'] == null
      ? null
      : ExamSession.fromJson(json['examSession']),
  title: json['title'] as String,
  description: json['description'] as String?,
  anonymous: json['anonymous'] as bool,
);

Map<String, dynamic> _$UpdateResourceRequestToJson(
  UpdateResourceRequest instance,
) => <String, dynamic>{
  'subjectKey': instance.subjectKey,
  'type': instance.type,
  'examYear': instance.examYear,
  'examSession': instance.examSession,
  'title': instance.title,
  'description': instance.description,
  'anonymous': instance.anonymous,
};
