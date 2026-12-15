// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'moderation_log_dto.g.dart';

/// Action : MasquageAutomatique, Retrait, Retablissement, SignalementsRejetes, Suppression.
@JsonSerializable()
class ModerationLogDto {
  const ModerationLogDto({
    required this.action,
    required this.moderatorName,
    required this.reason,
    required this.note,
    required this.createdAt,
  });
  
  factory ModerationLogDto.fromJson(Map<String, Object?> json) => _$ModerationLogDtoFromJson(json);
  
  final String action;
  final String moderatorName;
  final ReportReason? reason;
  final String? note;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$ModerationLogDtoToJson(this);
}
