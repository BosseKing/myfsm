// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'target_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TargetRequest _$TargetRequestFromJson(Map<String, dynamic> json) =>
    TargetRequest(
      kind: TargetKind.fromJson(json['kind']),
      program: json['program'] as String?,
      level: (json['level'] as num?)?.toInt(),
      section: json['section'] as String?,
      td: (json['td'] as num?)?.toInt(),
      groupId: json['groupId'] as String?,
    );

Map<String, dynamic> _$TargetRequestToJson(TargetRequest instance) =>
    <String, dynamic>{
      'kind': instance.kind,
      'program': instance.program,
      'level': instance.level,
      'section': instance.section,
      'td': instance.td,
      'groupId': instance.groupId,
    };
