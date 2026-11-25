// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'member_club.g.dart';

/// Participation confirmée à un club actif (section « Clubs » d'un profil). ImageUrl : signée, 30 minutes.
@JsonSerializable()
class MemberClub {
  const MemberClub({
    required this.clubId,
    required this.name,
    required this.slug,
    required this.imageUrl,
    required this.position,
  });
  
  factory MemberClub.fromJson(Map<String, Object?> json) => _$MemberClubFromJson(json);
  
  final String clubId;
  final String name;
  final String slug;
  final String? imageUrl;
  final String? position;

  Map<String, Object?> toJson() => _$MemberClubToJson(this);
}
