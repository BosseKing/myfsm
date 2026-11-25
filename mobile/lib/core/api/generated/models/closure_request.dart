// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'closure_request.g.dart';

@JsonSerializable()
class ClosureRequest {
  const ClosureRequest({
    required this.label,
    required this.startDate,
    required this.endDate,
  });
  
  factory ClosureRequest.fromJson(Map<String, Object?> json) => _$ClosureRequestFromJson(json);
  
  /// Ex. : « Vacances d'hiver », « Semaine d'examens ».
  final String label;

  /// Premier jour sans cours.
  final DateTime startDate;

  /// Dernier jour sans cours (inclus).
  final DateTime endDate;

  Map<String, Object?> toJson() => _$ClosureRequestToJson(this);
}
