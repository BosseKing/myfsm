// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_view.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProfileView _$ProfileViewFromJson(Map<String, dynamic> json) => ProfileView(
  userId: json['userId'] as String,
  handle: json['handle'] as String,
  firstName: json['firstName'] as String,
  lastName: json['lastName'] as String,
  role: json['role'] as String,
  classLabel: json['classLabel'] as String?,
  bio: json['bio'] as String?,
  tags: (json['tags'] as List<dynamic>).map((e) => e as String).toList(),
  linkedIn: json['linkedIn'] as String?,
  gitHub: json['gitHub'] as String?,
  website: json['website'] as String?,
  avatarUrl: json['avatarUrl'] as String?,
  avatarSmallUrl: json['avatarSmallUrl'] as String?,
  bannerUrl: json['bannerUrl'] as String?,
  bannerSmallUrl: json['bannerSmallUrl'] as String?,
  relation: Relation.fromJson(json['relation']),
  requestId: json['requestId'] as String?,
  canRequest: json['canRequest'] as bool,
  cannotRequestReason: json['cannotRequestReason'] as String?,
  cooldownUntil: json['cooldownUntil'] == null
      ? null
      : DateTime.parse(json['cooldownUntil'] as String),
  canSeeConnections: json['canSeeConnections'] as bool,
  connectionCount: (json['connectionCount'] as num?)?.toInt(),
  mutualCount: (json['mutualCount'] as num).toInt(),
  mutual: (json['mutual'] as List<dynamic>)
      .map((e) => PersonCard.fromJson(e as Map<String, dynamic>))
      .toList(),
  clubs: (json['clubs'] as List<dynamic>)
      .map((e) => MemberClub.fromJson(e as Map<String, dynamic>))
      .toList(),
  resourceCount: (json['resourceCount'] as num).toInt(),
  postCount: (json['postCount'] as num).toInt(),
  reportedByMe: json['reportedByMe'] as bool,
  privacy: json['privacy'] == null
      ? null
      : ProfilePrivacy.fromJson(json['privacy'] as Map<String, dynamic>),
  postingBan: json['postingBan'] == null
      ? null
      : PostingBanDto.fromJson(json['postingBan'] as Map<String, dynamic>),
);

Map<String, dynamic> _$ProfileViewToJson(ProfileView instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'handle': instance.handle,
      'firstName': instance.firstName,
      'lastName': instance.lastName,
      'role': instance.role,
      'classLabel': instance.classLabel,
      'bio': instance.bio,
      'tags': instance.tags,
      'linkedIn': instance.linkedIn,
      'gitHub': instance.gitHub,
      'website': instance.website,
      'avatarUrl': instance.avatarUrl,
      'avatarSmallUrl': instance.avatarSmallUrl,
      'bannerUrl': instance.bannerUrl,
      'bannerSmallUrl': instance.bannerSmallUrl,
      'relation': instance.relation,
      'requestId': instance.requestId,
      'canRequest': instance.canRequest,
      'cannotRequestReason': instance.cannotRequestReason,
      'cooldownUntil': instance.cooldownUntil?.toIso8601String(),
      'canSeeConnections': instance.canSeeConnections,
      'connectionCount': instance.connectionCount,
      'mutualCount': instance.mutualCount,
      'mutual': instance.mutual,
      'clubs': instance.clubs,
      'resourceCount': instance.resourceCount,
      'postCount': instance.postCount,
      'reportedByMe': instance.reportedByMe,
      'privacy': instance.privacy,
      'postingBan': instance.postingBan,
    };
