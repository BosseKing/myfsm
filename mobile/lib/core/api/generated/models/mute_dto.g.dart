// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'mute_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MuteDto _$MuteDtoFromJson(Map<String, dynamic> json) => MuteDto(
  key: json['key'] as String,
  label: json['label'] as String,
  createdAt: DateTime.parse(json['createdAt'] as String),
);

Map<String, dynamic> _$MuteDtoToJson(MuteDto instance) => <String, dynamic>{
  'key': instance.key,
  'label': instance.label,
  'createdAt': instance.createdAt.toIso8601String(),
};
