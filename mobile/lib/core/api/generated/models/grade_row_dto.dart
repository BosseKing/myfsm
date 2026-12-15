// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'grade_status.dart';

part 'grade_row_dto.g.dart';

@JsonSerializable()
class GradeRowDto {
  const GradeRowDto({
    required this.userId,
    required this.name,
    required this.points,
    required this.comment,
    required this.status,
    required this.leftCourse,
  });
  
  factory GradeRowDto.fromJson(Map<String, Object?> json) => _$GradeRowDtoFromJson(json);
  
  final String userId;
  final String name;
  final double? points;
  final String? comment;
  final GradeStatus? status;
  final bool leftCourse;

  Map<String, Object?> toJson() => _$GradeRowDtoToJson(this);
}
