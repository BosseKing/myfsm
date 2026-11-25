// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'quota_response.g.dart';

@JsonSerializable()
class QuotaResponse {
  const QuotaResponse({
    required this.used,
    required this.limit,
    required this.resetsAt,
  });
  
  factory QuotaResponse.fromJson(Map<String, Object?> json) => _$QuotaResponseFromJson(json);
  
  final int used;
  final int limit;
  final DateTime resetsAt;

  Map<String, Object?> toJson() => _$QuotaResponseToJson(this);
}
