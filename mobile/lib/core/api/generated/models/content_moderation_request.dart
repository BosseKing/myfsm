// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'content_moderation_request.g.dart';

/// Note : explication obligatoire pour un retrait.
@JsonSerializable()
class ContentModerationRequest {
  const ContentModerationRequest({
    required this.reason,
    required this.note,
  });
  
  factory ContentModerationRequest.fromJson(Map<String, Object?> json) => _$ContentModerationRequestFromJson(json);
  
  final ReportReason? reason;
  final String? note;

  Map<String, Object?> toJson() => _$ContentModerationRequestToJson(this);
}
