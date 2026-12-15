// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'pilot_teacher_dto.g.dart';

@JsonSerializable()
class PilotTeacherDto {
  const PilotTeacherDto({
    required this.userId,
    required this.name,
    required this.addedAt,
    required this.courseCount,
  });
  
  factory PilotTeacherDto.fromJson(Map<String, Object?> json) => _$PilotTeacherDtoFromJson(json);
  
  final String userId;
  final String name;
  final DateTime addedAt;
  final int courseCount;

  Map<String, Object?> toJson() => _$PilotTeacherDtoToJson(this);
}
