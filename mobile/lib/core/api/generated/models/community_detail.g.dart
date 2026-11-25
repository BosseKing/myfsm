// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_detail.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunityDetail _$CommunityDetailFromJson(Map<String, dynamic> json) =>
    CommunityDetail(
      community: CommunitySummary.fromJson(
        json['community'] as Map<String, dynamic>,
      ),
      description: json['description'] as String,
      contact: json['contact'] as String?,
      statusReason: json['statusReason'] as String?,
      contentVisible: json['contentVisible'] as bool,
      canPublish: json['canPublish'] as bool,
      canManage: json['canManage'] as bool,
      canUploadVideo: json['canUploadVideo'] as bool,
      videoUsedBytes: (json['videoUsedBytes'] as num?)?.toInt(),
      videoQuotaBytes: (json['videoQuotaBytes'] as num?)?.toInt(),
      rejoinBlockedUntil: json['rejoinBlockedUntil'] == null
          ? null
          : DateTime.parse(json['rejoinBlockedUntil'] as String),
      createdAt: DateTime.parse(json['createdAt'] as String),
      imageId: json['imageId'] as String?,
    );

Map<String, dynamic> _$CommunityDetailToJson(CommunityDetail instance) =>
    <String, dynamic>{
      'community': instance.community,
      'description': instance.description,
      'contact': instance.contact,
      'statusReason': instance.statusReason,
      'contentVisible': instance.contentVisible,
      'canPublish': instance.canPublish,
      'canManage': instance.canManage,
      'canUploadVideo': instance.canUploadVideo,
      'videoUsedBytes': instance.videoUsedBytes,
      'videoQuotaBytes': instance.videoQuotaBytes,
      'rejoinBlockedUntil': instance.rejoinBlockedUntil?.toIso8601String(),
      'createdAt': instance.createdAt.toIso8601String(),
      'imageId': instance.imageId,
    };
