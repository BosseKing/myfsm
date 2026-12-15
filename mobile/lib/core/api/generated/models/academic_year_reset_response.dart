// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'academic_year_reset_response.g.dart';

@JsonSerializable()
class AcademicYearResetResponse {
  const AcademicYearResetResponse({
    required this.affectedStudents,
  });
  
  factory AcademicYearResetResponse.fromJson(Map<String, Object?> json) => _$AcademicYearResetResponseFromJson(json);
  
  final int affectedStudents;

  Map<String, Object?> toJson() => _$AcademicYearResetResponseToJson(this);
}
