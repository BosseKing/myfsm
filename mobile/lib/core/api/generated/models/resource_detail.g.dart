// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_detail.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceDetail _$ResourceDetailFromJson(Map<String, dynamic> json) =>
    ResourceDetail(
      resource: ResourceListItem.fromJson(
        json['resource'] as Map<String, dynamic>,
      ),
      description: json['description'] as String?,
      anonymous: json['anonymous'] as bool,
      isMine: json['isMine'] as bool,
      canModerate: json['canModerate'] as bool,
      reportCount: (json['reportCount'] as num).toInt(),
      reportedByMe: json['reportedByMe'] as bool,
      removalReason: json['removalReason'] as String?,
    );

Map<String, dynamic> _$ResourceDetailToJson(ResourceDetail instance) =>
    <String, dynamic>{
      'resource': instance.resource,
      'description': instance.description,
      'anonymous': instance.anonymous,
      'isMine': instance.isMine,
      'canModerate': instance.canModerate,
      'reportCount': instance.reportCount,
      'reportedByMe': instance.reportedByMe,
      'removalReason': instance.removalReason,
    };
