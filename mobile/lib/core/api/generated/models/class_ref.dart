// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'class_ref.g.dart';

@JsonSerializable()
class ClassRef {
  const ClassRef({
    required this.id,
    required this.name,
  });
  
  factory ClassRef.fromJson(Map<String, Object?> json) => _$ClassRefFromJson(json);
  
  final String id;
  final String name;

  Map<String, Object?> toJson() => _$ClassRefToJson(this);
}
