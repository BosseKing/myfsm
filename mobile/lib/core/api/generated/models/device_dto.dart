// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'device_dto.g.dart';

@JsonSerializable()
class DeviceDto {
  const DeviceDto({
    required this.id,
    required this.label,
    required this.createdAt,
    required this.lastSuccessAt,
    required this.thisDevice,
  });
  
  factory DeviceDto.fromJson(Map<String, Object?> json) => _$DeviceDtoFromJson(json);
  
  final String id;
  final String? label;
  final DateTime createdAt;
  final DateTime? lastSuccessAt;
  final bool thisDevice;

  Map<String, Object?> toJson() => _$DeviceDtoToJson(this);
}
