// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'storage_area.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

StorageArea _$StorageAreaFromJson(Map<String, dynamic> json) => StorageArea(
  area: json['area'] as String,
  bytes: (json['bytes'] as num).toInt(),
);

Map<String, dynamic> _$StorageAreaToJson(StorageArea instance) =>
    <String, dynamic>{'area': instance.area, 'bytes': instance.bytes};
