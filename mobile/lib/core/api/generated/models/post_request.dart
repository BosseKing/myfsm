// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'post_kind.dart';

part 'post_request.g.dart';

/// Publication. ImageIds : images envoyées avant (10 au plus). VideoId : vidéo envoyée (clubs validés).///
/// VideoLink : lien YouTube ou Facebook. Événement (clubs) : EventStartsAt obligatoire, EventPlace facultatif.
@JsonSerializable()
class PostRequest {
  const PostRequest({
    required this.body,
    required this.imageIds,
    required this.videoId,
    required this.videoLink,
    this.kind,
    this.eventStartsAt,
    this.eventPlace,
    this.resourceIds,
  });
  
  factory PostRequest.fromJson(Map<String, Object?> json) => _$PostRequestFromJson(json);
  
  final String body;
  final List<String>? imageIds;
  final String? videoId;
  final String? videoLink;
  final PostKind? kind;
  final DateTime? eventStartsAt;
  final String? eventPlace;
  final List<String>? resourceIds;

  Map<String, Object?> toJson() => _$PostRequestToJson(this);
}
