// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'grade_request.g.dart';

@JsonSerializable()
class GradeRequest {
  const GradeRequest({
    required this.points,
    required this.comment,
  });
  
  factory GradeRequest.fromJson(Map<String, Object?> json) => _$GradeRequestFromJson(json);
  
  final double? points;
  final String? comment;

  Map<String, Object?> toJson() => _$GradeRequestToJson(this);
}
