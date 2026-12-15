// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'version_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

VersionDto _$VersionDtoFromJson(Map<String, dynamic> json) => VersionDto(
  id: json['id'] as String,
  number: (json['number'] as num).toInt(),
  submittedBy: PersonRef.fromJson(json['submittedBy'] as Map<String, dynamic>),
  submittedAt: DateTime.parse(json['submittedAt'] as String),
  dueAtSnapshot: DateTime.parse(json['dueAtSnapshot'] as String),
  lateValue: json['late'] as bool,
  current: json['current'] as bool,
  files: (json['files'] as List<dynamic>)
      .map((e) => CourseFileDto.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$VersionDtoToJson(VersionDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'number': instance.number,
      'submittedBy': instance.submittedBy,
      'submittedAt': instance.submittedAt.toIso8601String(),
      'dueAtSnapshot': instance.dueAtSnapshot.toIso8601String(),
      'late': instance.lateValue,
      'current': instance.current,
      'files': instance.files,
    };
