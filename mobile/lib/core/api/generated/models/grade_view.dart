// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'grade_view.g.dart';

@JsonSerializable()
class GradeView {
  const GradeView({
    required this.points,
    required this.maxPoints,
    required this.comment,
    required this.publishedAt,
    required this.average,
  });
  
  factory GradeView.fromJson(Map<String, Object?> json) => _$GradeViewFromJson(json);
  
  final double? points;
  final double maxPoints;
  final String? comment;
  final DateTime? publishedAt;
  final double? average;

  Map<String, Object?> toJson() => _$GradeViewToJson(this);
}
