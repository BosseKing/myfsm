// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'invitation_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InvitationDto _$InvitationDtoFromJson(Map<String, dynamic> json) =>
    InvitationDto(
      group: CommunitySummary.fromJson(json['group'] as Map<String, dynamic>),
      invitedBy: json['invitedBy'] as String,
      invitedAt: DateTime.parse(json['invitedAt'] as String),
    );

Map<String, dynamic> _$InvitationDtoToJson(InvitationDto instance) =>
    <String, dynamic>{
      'group': instance.group,
      'invitedBy': instance.invitedBy,
      'invitedAt': instance.invitedAt.toIso8601String(),
    };
