// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'uploaded_image.g.dart';

@JsonSerializable()
class UploadedImage {
  const UploadedImage({
    required this.id,
    required this.url,
    required this.width,
    required this.height,
  });
  
  factory UploadedImage.fromJson(Map<String, Object?> json) => _$UploadedImageFromJson(json);
  
  final String id;
  final String url;
  final int width;
  final int height;

  Map<String, Object?> toJson() => _$UploadedImageToJson(this);
}
