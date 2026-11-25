// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'moderation_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ModerationItem _$ModerationItemFromJson(Map<String, dynamic> json) =>
    ModerationItem(
      resource: ResourceListItem.fromJson(
        json['resource'] as Map<String, dynamic>,
      ),
      realUploader: json['realUploader'] as String,
      reportCount: (json['reportCount'] as num).toInt(),
      reasons: Map<String, int>.from(json['reasons'] as Map),
      comments: (json['comments'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$ModerationItemToJson(ModerationItem instance) =>
    <String, dynamic>{
      'resource': instance.resource,
      'realUploader': instance.realUploader,
      'reportCount': instance.reportCount,
      'reasons': instance.reasons,
      'comments': instance.comments,
    };
