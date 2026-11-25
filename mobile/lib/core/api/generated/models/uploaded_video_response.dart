// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'video_state.dart';

part 'uploaded_video_response.g.dart';

@JsonSerializable()
class UploadedVideoResponse {
  const UploadedVideoResponse({
    required this.videoId,
    required this.sizeBytes,
    required this.durationSeconds,
    required this.state,
  });
  
  factory UploadedVideoResponse.fromJson(Map<String, Object?> json) => _$UploadedVideoResponseFromJson(json);
  
  final String videoId;
  final int sizeBytes;
  final int durationSeconds;
  final VideoState state;

  Map<String, Object?> toJson() => _$UploadedVideoResponseToJson(this);
}
