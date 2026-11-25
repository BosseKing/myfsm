// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_role.dart';
import 'membership.dart';

part 'person_dto.g.dart';

/// Personne dans une communauté (comptes actifs seulement ; les comptes suspendus n'apparaissent pas).
@JsonSerializable()
class PersonDto {
  const PersonDto({
    required this.userId,
    required this.name,
    required this.accountRole,
    required this.classLabel,
    required this.role,
    required this.membership,
    required this.position,
    required this.since,
    required this.isMe,
    this.handle,
    this.avatarUrl,
  });
  
  factory PersonDto.fromJson(Map<String, Object?> json) => _$PersonDtoFromJson(json);
  
  final String userId;
  final String name;
  final String accountRole;
  final String? classLabel;
  final CommunityRole role;
  final Membership membership;
  final String? position;
  final DateTime? since;
  final bool isMe;
  final String? handle;
  final String? avatarUrl;

  Map<String, Object?> toJson() => _$PersonDtoToJson(this);
}
