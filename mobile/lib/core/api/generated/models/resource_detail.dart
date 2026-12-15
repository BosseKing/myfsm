// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'resource_list_item.dart';

part 'resource_detail.g.dart';

/// Détail d'une ressource, avec les droits de l'appelant.
@JsonSerializable()
class ResourceDetail {
  const ResourceDetail({
    required this.resource,
    required this.description,
    required this.anonymous,
    required this.isMine,
    required this.canModerate,
    required this.reportCount,
    required this.reportedByMe,
    required this.removalReason,
  });
  
  factory ResourceDetail.fromJson(Map<String, Object?> json) => _$ResourceDetailFromJson(json);
  
  final ResourceListItem resource;
  final String? description;
  final bool anonymous;
  final bool isMine;
  final bool canModerate;
  final int reportCount;
  final bool reportedByMe;
  final String? removalReason;

  Map<String, Object?> toJson() => _$ResourceDetailToJson(this);
}
