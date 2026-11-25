// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_reported_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkReportedItem _$NetworkReportedItemFromJson(Map<String, dynamic> json) =>
    NetworkReportedItem(
      targetType: NetworkReportTarget.fromJson(json['targetType']),
      targetId: json['targetId'] as String,
      person: PersonCard.fromJson(json['person'] as Map<String, dynamic>),
      preview: json['preview'] as String?,
      imageUrl: json['imageUrl'] as String?,
      state: json['state'] as String,
      reportCount: (json['reportCount'] as num).toInt(),
      reasons: (json['reasons'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      comments: (json['comments'] as List<dynamic>)
          .map((e) => e as String)
          .toList(),
      lastReportAt: DateTime.parse(json['lastReportAt'] as String),
      postId: json['postId'] as String?,
    );

Map<String, dynamic> _$NetworkReportedItemToJson(
  NetworkReportedItem instance,
) => <String, dynamic>{
  'targetType': instance.targetType,
  'targetId': instance.targetId,
  'person': instance.person,
  'preview': instance.preview,
  'imageUrl': instance.imageUrl,
  'state': instance.state,
  'reportCount': instance.reportCount,
  'reasons': instance.reasons,
  'comments': instance.comments,
  'lastReportAt': instance.lastReportAt.toIso8601String(),
  'postId': instance.postId,
};
