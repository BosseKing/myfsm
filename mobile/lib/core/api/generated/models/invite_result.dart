// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'invite_result.g.dart';

/// Résultat par personne : Invited, AlreadyMember, AlreadyInvited, Ignored, Blocked.
@JsonSerializable()
class InviteResult {
  const InviteResult({
    required this.userId,
    required this.outcome,
  });
  
  factory InviteResult.fromJson(Map<String, Object?> json) => _$InviteResultFromJson(json);
  
  final String userId;
  final String outcome;

  Map<String, Object?> toJson() => _$InviteResultToJson(this);
}
