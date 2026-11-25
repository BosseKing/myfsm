// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'target_kind.dart';

part 'target_dto.g.dart';

@JsonSerializable()
class TargetDto {
  const TargetDto({
    required this.kind,
    required this.program,
    required this.level,
    required this.section,
    required this.td,
    required this.groupId,
    required this.label,
  });
  
  factory TargetDto.fromJson(Map<String, Object?> json) => _$TargetDtoFromJson(json);
  
  final TargetKind kind;
  final String? program;
  final int? level;
  final String? section;
  final int? td;
  final String? groupId;
  final String label;

  Map<String, Object?> toJson() => _$TargetDtoToJson(this);
}
