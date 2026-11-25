// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'storage_area.g.dart';

@JsonSerializable()
class StorageArea {
  const StorageArea({
    required this.area,
    required this.bytes,
  });
  
  factory StorageArea.fromJson(Map<String, Object?> json) => _$StorageAreaFromJson(json);
  
  final String area;
  final int bytes;

  Map<String, Object?> toJson() => _$StorageAreaToJson(this);
}
