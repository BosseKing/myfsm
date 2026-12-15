// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'report_reason.dart';

part 'community_moderation_request.g.dart';

@JsonSerializable()
class CommunityModerationRequest {
  const CommunityModerationRequest({
    required this.reason,
    required this.note,
  });
  
  factory CommunityModerationRequest.fromJson(Map<String, Object?> json) => _$CommunityModerationRequestFromJson(json);
  
  final ReportReason? reason;
  final String? note;

  Map<String, Object?> toJson() => _$CommunityModerationRequestToJson(this);
}
