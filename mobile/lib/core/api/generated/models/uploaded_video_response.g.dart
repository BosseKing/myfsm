// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'uploaded_video_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UploadedVideoResponse _$UploadedVideoResponseFromJson(
  Map<String, dynamic> json,
) => UploadedVideoResponse(
  videoId: json['videoId'] as String,
  sizeBytes: (json['sizeBytes'] as num).toInt(),
  durationSeconds: (json['durationSeconds'] as num).toInt(),
  state: VideoState.fromJson(json['state']),
);

Map<String, dynamic> _$UploadedVideoResponseToJson(
  UploadedVideoResponse instance,
) => <String, dynamic>{
  'videoId': instance.videoId,
  'sizeBytes': instance.sizeBytes,
  'durationSeconds': instance.durationSeconds,
  'state': instance.state,
};
