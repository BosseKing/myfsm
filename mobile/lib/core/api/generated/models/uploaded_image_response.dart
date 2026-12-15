// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'uploaded_image_response.g.dart';

@JsonSerializable()
class UploadedImageResponse {
  const UploadedImageResponse({
    required this.imageId,
    required this.url,
    required this.width,
    required this.height,
  });
  
  factory UploadedImageResponse.fromJson(Map<String, Object?> json) => _$UploadedImageResponseFromJson(json);
  
  final String imageId;
  final String url;
  final int? width;
  final int? height;

  Map<String, Object?> toJson() => _$UploadedImageResponseToJson(this);
}
