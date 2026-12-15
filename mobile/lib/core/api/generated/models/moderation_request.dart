// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'moderation_request.g.dart';

/// Reason : motif (ContenuProtege bloque aussi le fichier). Note : explication obligatoire pour un retrait.
@JsonSerializable()
class ModerationRequest {
  const ModerationRequest({
    required this.reason,
    required this.note,
  });
  
  factory ModerationRequest.fromJson(Map<String, Object?> json) => _$ModerationRequestFromJson(json);
  
  final ReportReason? reason;
  final String? note;

  Map<String, Object?> toJson() => _$ModerationRequestToJson(this);
}
