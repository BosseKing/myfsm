// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'device_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

DeviceDto _$DeviceDtoFromJson(Map<String, dynamic> json) => DeviceDto(
  id: json['id'] as String,
  label: json['label'] as String?,
  createdAt: DateTime.parse(json['createdAt'] as String),
  lastSuccessAt: json['lastSuccessAt'] == null
      ? null
      : DateTime.parse(json['lastSuccessAt'] as String),
  thisDevice: json['thisDevice'] as bool,
);

Map<String, dynamic> _$DeviceDtoToJson(DeviceDto instance) => <String, dynamic>{
  'id': instance.id,
  'label': instance.label,
  'createdAt': instance.createdAt.toIso8601String(),
  'lastSuccessAt': instance.lastSuccessAt?.toIso8601String(),
  'thisDevice': instance.thisDevice,
};
