// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'network_visibility.dart';

part 'network_post_request.g.dart';

/// Texte en Markdown limité ; 10 images au plus (envoyées avant via /images) ; lien YouTube ou Facebook facultatif.///
/// Visibility : Mes connexions ou Toute la FSM.
@JsonSerializable()
class NetworkPostRequest {
  const NetworkPostRequest({
    required this.body,
    required this.visibility,
    required this.imageIds,
    required this.videoUrl,
    this.resourceIds,
  });
  
  factory NetworkPostRequest.fromJson(Map<String, Object?> json) => _$NetworkPostRequestFromJson(json);
  
  final String? body;
  final NetworkVisibility visibility;
  final List<String>? imageIds;
  final String? videoUrl;
  final List<String>? resourceIds;

  Map<String, Object?> toJson() => _$NetworkPostRequestToJson(this);
}
