// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'announcement_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AnnouncementRequest _$AnnouncementRequestFromJson(Map<String, dynamic> json) =>
    AnnouncementRequest(
      title: json['title'] as String,
      body: json['body'] as String,
      category: AnnouncementCategory.fromJson(json['category']),
      targets: (json['targets'] as List<dynamic>)
          .map((e) => TargetRequest.fromJson(e as Map<String, dynamic>))
          .toList(),
      fileIds: (json['fileIds'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
      isImportant: json['isImportant'] as bool,
      pinnedUntil: json['pinnedUntil'] == null
          ? null
          : DateTime.parse(json['pinnedUntil'] as String),
      expiresAt: json['expiresAt'] == null
          ? null
          : DateTime.parse(json['expiresAt'] as String),
      resourceIds: (json['resourceIds'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
      commentsEnabled: json['commentsEnabled'] as bool? ?? true,
    );

Map<String, dynamic> _$AnnouncementRequestToJson(
  AnnouncementRequest instance,
) => <String, dynamic>{
  'title': instance.title,
  'body': instance.body,
  'category': instance.category,
  'targets': instance.targets,
  'fileIds': instance.fileIds,
  'isImportant': instance.isImportant,
  'pinnedUntil': instance.pinnedUntil?.toIso8601String(),
  'expiresAt': instance.expiresAt?.toIso8601String(),
  'commentsEnabled': instance.commentsEnabled,
  'resourceIds': instance.resourceIds,
};
