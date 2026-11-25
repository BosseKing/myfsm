// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_resources.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProfileResources _$ProfileResourcesFromJson(Map<String, dynamic> json) =>
    ProfileResources(
      items: (json['items'] as List<dynamic>)
          .map((e) => SharedResource.fromJson(e as Map<String, dynamic>))
          .toList(),
      total: (json['total'] as num).toInt(),
    );

Map<String, dynamic> _$ProfileResourcesToJson(ProfileResources instance) =>
    <String, dynamic>{'items': instance.items, 'total': instance.total};
