// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunitySummary _$CommunitySummaryFromJson(Map<String, dynamic> json) =>
    CommunitySummary(
      id: json['id'] as String,
      kind: CommunityKind.fromJson(json['kind']),
      name: json['name'] as String,
      slug: json['slug'] as String,
      imageUrl: json['imageUrl'] as String?,
      category: json['category'] == null
          ? null
          : ClubCategory.fromJson(json['category']),
      visibility: json['visibility'] == null
          ? null
          : GroupVisibility.fromJson(json['visibility']),
      status: CommunityStatus.fromJson(json['status']),
      shortDescription: json['shortDescription'] as String,
      followerCount: (json['followerCount'] as num).toInt(),
      memberCount: (json['memberCount'] as num).toInt(),
      iFollow: json['iFollow'] as bool,
      myRole: CommunityRole.fromJson(json['myRole']),
      myMembership: Membership.fromJson(json['myMembership']),
    );

Map<String, dynamic> _$CommunitySummaryToJson(CommunitySummary instance) =>
    <String, dynamic>{
      'id': instance.id,
      'kind': instance.kind,
      'name': instance.name,
      'slug': instance.slug,
      'imageUrl': instance.imageUrl,
      'category': instance.category,
      'visibility': instance.visibility,
      'status': instance.status,
      'shortDescription': instance.shortDescription,
      'followerCount': instance.followerCount,
      'memberCount': instance.memberCount,
      'iFollow': instance.iFollow,
      'myRole': instance.myRole,
      'myMembership': instance.myMembership,
    };
