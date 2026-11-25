// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'network_video.g.dart';

/// Source : « YouTube » (Ref = identifiant) ou « Facebook » (Ref = adresse) ; lecteur chargé au clic.
@JsonSerializable()
class NetworkVideo {
  const NetworkVideo({
    required this.source,
    required this.ref,
  });
  
  factory NetworkVideo.fromJson(Map<String, Object?> json) => _$NetworkVideoFromJson(json);
  
  final String source;
  final String ref;

  Map<String, Object?> toJson() => _$NetworkVideoToJson(this);
}
