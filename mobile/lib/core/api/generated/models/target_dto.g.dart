// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'target_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

TargetDto _$TargetDtoFromJson(Map<String, dynamic> json) => TargetDto(
  kind: TargetKind.fromJson(json['kind']),
  program: json['program'] as String?,
  level: (json['level'] as num?)?.toInt(),
  section: json['section'] as String?,
  td: (json['td'] as num?)?.toInt(),
  groupId: json['groupId'] as String?,
  label: json['label'] as String,
);

Map<String, dynamic> _$TargetDtoToJson(TargetDto instance) => <String, dynamic>{
  'kind': instance.kind,
  'program': instance.program,
  'level': instance.level,
  'section': instance.section,
  'td': instance.td,
  'groupId': instance.groupId,
  'label': instance.label,
};
