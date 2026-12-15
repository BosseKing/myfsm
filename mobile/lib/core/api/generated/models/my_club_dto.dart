// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'club_category.dart';
import 'community_role.dart';

part 'my_club_dto.g.dart';

/// Participation confirmée à un club (profil).
@JsonSerializable()
class MyClubDto {
  const MyClubDto({
    required this.clubId,
    required this.name,
    required this.slug,
    required this.imageUrl,
    required this.category,
    required this.role,
    required this.position,
  });
  
  factory MyClubDto.fromJson(Map<String, Object?> json) => _$MyClubDtoFromJson(json);
  
  final String clubId;
  final String name;
  final String slug;
  final String? imageUrl;
  final ClubCategory? category;
  final CommunityRole role;
  final String? position;

  Map<String, Object?> toJson() => _$MyClubDtoToJson(this);
}
