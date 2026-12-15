// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_summary.dart';

part 'invitation_dto.g.dart';

/// Invitation reçue dans un groupe.
@JsonSerializable()
class InvitationDto {
  const InvitationDto({
    required this.group,
    required this.invitedBy,
    required this.invitedAt,
  });
  
  factory InvitationDto.fromJson(Map<String, Object?> json) => _$InvitationDtoFromJson(json);
  
  final CommunitySummary group;
  final String invitedBy;
  final DateTime invitedAt;

  Map<String, Object?> toJson() => _$InvitationDtoToJson(this);
}
