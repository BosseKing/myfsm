// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'closure_dto.g.dart';

@JsonSerializable()
class ClosureDto {
  const ClosureDto({
    required this.id,
    required this.label,
    required this.startDate,
    required this.endDate,
    required this.createdBy,
    required this.createdAt,
  });
  
  factory ClosureDto.fromJson(Map<String, Object?> json) => _$ClosureDtoFromJson(json);
  
  final String id;
  final String label;
  final DateTime startDate;
  final DateTime endDate;
  final String createdBy;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$ClosureDtoToJson(this);
}
