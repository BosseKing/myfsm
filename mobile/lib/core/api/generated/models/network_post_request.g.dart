// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_post_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkPostRequest _$NetworkPostRequestFromJson(Map<String, dynamic> json) =>
    NetworkPostRequest(
      body: json['body'] as String?,
      visibility: NetworkVisibility.fromJson(json['visibility']),
      imageIds: (json['imageIds'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
      videoUrl: json['videoUrl'] as String?,
      resourceIds: (json['resourceIds'] as List<dynamic>?)
          ?.map((e) => e as String)
          .toList(),
    );

Map<String, dynamic> _$NetworkPostRequestToJson(NetworkPostRequest instance) =>
    <String, dynamic>{
      'body': instance.body,
      'visibility': instance.visibility,
      'imageIds': instance.imageIds,
      'videoUrl': instance.videoUrl,
      'resourceIds': instance.resourceIds,
    };
