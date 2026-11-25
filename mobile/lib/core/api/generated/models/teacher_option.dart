// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'teacher_option.g.dart';

@JsonSerializable()
class TeacherOption {
  const TeacherOption({
    required this.userId,
    required this.name,
    required this.isPilot,
  });
  
  factory TeacherOption.fromJson(Map<String, Object?> json) => _$TeacherOptionFromJson(json);
  
  final String userId;
  final String name;
  final bool isPilot;

  Map<String, Object?> toJson() => _$TeacherOptionToJson(this);
}
