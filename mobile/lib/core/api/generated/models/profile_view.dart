// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'member_club.dart';
import 'person_card.dart';
import 'posting_ban_dto.dart';
import 'profile_privacy.dart';
import 'relation.dart';

part 'profile_view.g.dart';

/// Profil public.<br />.///
/// ClassLabel : filière et niveau (la classe exacte reste privée).<br />.///
/// AvatarUrl : 400 px ; AvatarSmallUrl : 96 px ; BannerUrl : 1 500×500 ; BannerSmallUrl : 600×200 (null : initiales / fond uni).<br />.///
/// RequestId : demande en cours (envoyée ou reçue).<br />.///
/// CanRequest / CannotRequestReason : « Se connecter » possible, sinon pourquoi (policy, cooldown, limit).<br />.///
/// ConnectionCount : null si la liste des connexions est cachée au lecteur.<br />.///
/// Mutual : quelques connexions en commun (vide si la personne a choisi « Moi seul » : seul le nombre est donné).<br />.///
/// Privacy / PostingBan : seulement sur mon propre profil.
@JsonSerializable()
class ProfileView {
  const ProfileView({
    required this.userId,
    required this.handle,
    required this.firstName,
    required this.lastName,
    required this.role,
    required this.classLabel,
    required this.bio,
    required this.tags,
    required this.linkedIn,
    required this.gitHub,
    required this.website,
    required this.avatarUrl,
    required this.avatarSmallUrl,
    required this.bannerUrl,
    required this.bannerSmallUrl,
    required this.relation,
    required this.requestId,
    required this.canRequest,
    required this.cannotRequestReason,
    required this.cooldownUntil,
    required this.canSeeConnections,
    required this.connectionCount,
    required this.mutualCount,
    required this.mutual,
    required this.clubs,
    required this.resourceCount,
    required this.postCount,
    required this.reportedByMe,
    required this.privacy,
    required this.postingBan,
  });
  
  factory ProfileView.fromJson(Map<String, Object?> json) => _$ProfileViewFromJson(json);
  
  final String userId;
  final String handle;
  final String firstName;
  final String lastName;
  final String role;
  final String? classLabel;
  final String? bio;
  final List<String> tags;
  final String? linkedIn;
  final String? gitHub;
  final String? website;
  final String? avatarUrl;
  final String? avatarSmallUrl;
  final String? bannerUrl;
  final String? bannerSmallUrl;
  final Relation relation;
  final String? requestId;
  final bool canRequest;
  final String? cannotRequestReason;
  final DateTime? cooldownUntil;
  final bool canSeeConnections;
  final int? connectionCount;
  final int mutualCount;
  final List<PersonCard> mutual;
  final List<MemberClub> clubs;
  final int resourceCount;
  final int postCount;
  final bool reportedByMe;
  final ProfilePrivacy? privacy;
  final PostingBanDto? postingBan;

  Map<String, Object?> toJson() => _$ProfileViewToJson(this);
}
