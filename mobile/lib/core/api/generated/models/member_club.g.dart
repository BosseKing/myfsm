// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'member_club.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MemberClub _$MemberClubFromJson(Map<String, dynamic> json) => MemberClub(
  clubId: json['clubId'] as String,
  name: json['name'] as String,
  slug: json['slug'] as String,
  imageUrl: json['imageUrl'] as String?,
  position: json['position'] as String?,
);

Map<String, dynamic> _$MemberClubToJson(MemberClub instance) =>
    <String, dynamic>{
      'clubId': instance.clubId,
      'name': instance.name,
      'slug': instance.slug,
      'imageUrl': instance.imageUrl,
      'position': instance.position,
    };
