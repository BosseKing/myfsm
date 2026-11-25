// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'subject_option.g.dart';

@JsonSerializable()
class SubjectOption {
  const SubjectOption({
    required this.key,
    required this.name,
  });
  
  factory SubjectOption.fromJson(Map<String, Object?> json) => _$SubjectOptionFromJson(json);
  
  final String key;
  final String name;

  Map<String, Object?> toJson() => _$SubjectOptionToJson(this);
}
