// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'announcement_detail.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AnnouncementDetail _$AnnouncementDetailFromJson(Map<String, dynamic> json) =>
    AnnouncementDetail(
      announcement: AnnouncementSummary.fromJson(
        json['announcement'] as Map<String, dynamic>,
      ),
      body: json['body'] as String,
      targetDetails: (json['targetDetails'] as List<dynamic>)
          .map((e) => TargetDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      attachments: (json['attachments'] as List<dynamic>)
          .map((e) => AttachmentDto.fromJson(e as Map<String, dynamic>))
          .toList(),
      commentsEnabled: json['commentsEnabled'] as bool,
      canComment: json['canComment'] as bool,
      canEdit: json['canEdit'] as bool,
      canModerate: json['canModerate'] as bool,
      reportCount: (json['reportCount'] as num).toInt(),
      reportedByMe: json['reportedByMe'] as bool,
      removalReason: json['removalReason'] as String?,
      resources: (json['resources'] as List<dynamic>)
          .map((e) => ResourceLink.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$AnnouncementDetailToJson(AnnouncementDetail instance) =>
    <String, dynamic>{
      'announcement': instance.announcement,
      'body': instance.body,
      'targetDetails': instance.targetDetails,
      'attachments': instance.attachments,
      'commentsEnabled': instance.commentsEnabled,
      'canComment': instance.canComment,
      'canEdit': instance.canEdit,
      'canModerate': instance.canModerate,
      'reportCount': instance.reportCount,
      'reportedByMe': instance.reportedByMe,
      'removalReason': instance.removalReason,
      'resources': instance.resources,
    };
