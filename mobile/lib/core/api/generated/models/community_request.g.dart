// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunityRequest _$CommunityRequestFromJson(Map<String, dynamic> json) =>
    CommunityRequest(
      name: json['name'] as String,
      description: json['description'] as String,
      imageId: json['imageId'] as String?,
      category: json['category'] == null
          ? null
          : ClubCategory.fromJson(json['category']),
      contact: json['contact'] as String?,
      visibility: json['visibility'] == null
          ? null
          : GroupVisibility.fromJson(json['visibility']),
    );

Map<String, dynamic> _$CommunityRequestToJson(CommunityRequest instance) =>
    <String, dynamic>{
      'name': instance.name,
      'description': instance.description,
      'imageId': instance.imageId,
      'category': instance.category,
      'contact': instance.contact,
      'visibility': instance.visibility,
    };
