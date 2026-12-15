// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'moderation_decision.g.dart';

@JsonSerializable()
class ModerationDecision {
  const ModerationDecision({
    required this.reason,
  });
  
  factory ModerationDecision.fromJson(Map<String, Object?> json) => _$ModerationDecisionFromJson(json);
  
  final String? reason;

  Map<String, Object?> toJson() => _$ModerationDecisionToJson(this);
}
