// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'open_result.g.dart';

@JsonSerializable()
class OpenResult {
  const OpenResult({
    required this.url,
    required this.unavailable,
  });
  
  factory OpenResult.fromJson(Map<String, Object?> json) => _$OpenResultFromJson(json);
  
  final String? url;
  final bool unavailable;

  Map<String, Object?> toJson() => _$OpenResultToJson(this);
}
