// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'club_category.dart';
import 'community_kind.dart';
import 'community_role.dart';
import 'community_status.dart';
import 'group_visibility.dart';
import 'membership.dart';

part 'community_summary.g.dart';

/// Carte d'annuaire (clubs) ou de liste (groupes). MyRole / MyMembership : ma place dans la communauté.
@JsonSerializable()
class CommunitySummary {
  const CommunitySummary({
    required this.id,
    required this.kind,
    required this.name,
    required this.slug,
    required this.imageUrl,
    required this.category,
    required this.visibility,
    required this.status,
    required this.shortDescription,
    required this.followerCount,
    required this.memberCount,
    required this.iFollow,
    required this.myRole,
    required this.myMembership,
  });
  
  factory CommunitySummary.fromJson(Map<String, Object?> json) => _$CommunitySummaryFromJson(json);
  
  final String id;
  final CommunityKind kind;
  final String name;
  final String slug;
  final String? imageUrl;
  final ClubCategory? category;
  final GroupVisibility? visibility;
  final CommunityStatus status;
  final String shortDescription;
  final int followerCount;
  final int memberCount;
  final bool iFollow;
  final CommunityRole myRole;
  final Membership myMembership;

  Map<String, Object?> toJson() => _$CommunitySummaryToJson(this);
}
