// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'my_club_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MyClubDto _$MyClubDtoFromJson(Map<String, dynamic> json) => MyClubDto(
  clubId: json['clubId'] as String,
  name: json['name'] as String,
  slug: json['slug'] as String,
  imageUrl: json['imageUrl'] as String?,
  category: json['category'] == null
      ? null
      : ClubCategory.fromJson(json['category']),
  role: CommunityRole.fromJson(json['role']),
  position: json['position'] as String?,
);

Map<String, dynamic> _$MyClubDtoToJson(MyClubDto instance) => <String, dynamic>{
  'clubId': instance.clubId,
  'name': instance.name,
  'slug': instance.slug,
  'imageUrl': instance.imageUrl,
  'category': instance.category,
  'role': instance.role,
  'position': instance.position,
};
