// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'person_ref.g.dart';

@JsonSerializable()
class PersonRef {
  const PersonRef({
    required this.userId,
    required this.name,
  });
  
  factory PersonRef.fromJson(Map<String, Object?> json) => _$PersonRefFromJson(json);
  
  final String userId;
  final String name;

  Map<String, Object?> toJson() => _$PersonRefToJson(this);
}
