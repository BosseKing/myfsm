// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'subject_summary.g.dart';

/// InTimetable : matière de l'emploi du temps en vigueur (sinon, matière d'un semestre précédent qui a des ressources).
@JsonSerializable()
class SubjectSummary {
  const SubjectSummary({
    required this.key,
    required this.name,
    required this.resourceCount,
    required this.inTimetable,
  });
  
  factory SubjectSummary.fromJson(Map<String, Object?> json) => _$SubjectSummaryFromJson(json);
  
  final String key;
  final String name;
  final int resourceCount;
  final bool inTimetable;

  Map<String, Object?> toJson() => _$SubjectSummaryToJson(this);
}
