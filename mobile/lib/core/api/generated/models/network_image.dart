// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'network_image.g.dart';

/// Image : Url (640 px) pour le fil, LargeUrl (1 280 px) pour l'agrandissement.
@JsonSerializable()
class NetworkImage {
  const NetworkImage({
    required this.id,
    required this.url,
    required this.largeUrl,
    required this.width,
    required this.height,
  });
  
  factory NetworkImage.fromJson(Map<String, Object?> json) => _$NetworkImageFromJson(json);
  
  final String id;
  final String url;
  final String largeUrl;
  final int width;
  final int height;

  Map<String, Object?> toJson() => _$NetworkImageToJson(this);
}
