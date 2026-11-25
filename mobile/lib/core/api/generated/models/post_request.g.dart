// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'post_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostRequest _$PostRequestFromJson(Map<String, dynamic> json) => PostRequest(
  body: json['body'] as String,
  imageIds: (json['imageIds'] as List<dynamic>?)
      ?.map((e) => e as String)
      .toList(),
  videoId: json['videoId'] as String?,
  videoLink: json['videoLink'] as String?,
  kind: json['kind'] == null ? null : PostKind.fromJson(json['kind']),
  eventStartsAt: json['eventStartsAt'] == null
      ? null
      : DateTime.parse(json['eventStartsAt'] as String),
  eventPlace: json['eventPlace'] as String?,
  resourceIds: (json['resourceIds'] as List<dynamic>?)
      ?.map((e) => e as String)
      .toList(),
);

Map<String, dynamic> _$PostRequestToJson(PostRequest instance) =>
    <String, dynamic>{
      'body': instance.body,
      'imageIds': instance.imageIds,
      'videoId': instance.videoId,
      'videoLink': instance.videoLink,
      'kind': instance.kind,
      'eventStartsAt': instance.eventStartsAt?.toIso8601String(),
      'eventPlace': instance.eventPlace,
      'resourceIds': instance.resourceIds,
    };
