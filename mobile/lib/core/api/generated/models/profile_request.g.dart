// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProfileRequest _$ProfileRequestFromJson(Map<String, dynamic> json) =>
    ProfileRequest(
      bio: json['bio'] as String?,
      tags: (json['tags'] as List<dynamic>?)?.map((e) => e as String).toList(),
      linkedIn: json['linkedIn'] as String?,
      gitHub: json['gitHub'] as String?,
      website: json['website'] as String?,
    );

Map<String, dynamic> _$ProfileRequestToJson(ProfileRequest instance) =>
    <String, dynamic>{
      'bio': instance.bio,
      'tags': instance.tags,
      'linkedIn': instance.linkedIn,
      'gitHub': instance.gitHub,
      'website': instance.website,
    };
