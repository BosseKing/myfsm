// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'resource_list_item.dart';

part 'moderation_item.g.dart';

/// Ressource à modérer : vrai déposant, signalements actifs par motif et commentaires.
@JsonSerializable()
class ModerationItem {
  const ModerationItem({
    required this.resource,
    required this.realUploader,
    required this.reportCount,
    required this.reasons,
    required this.comments,
  });
  
  factory ModerationItem.fromJson(Map<String, Object?> json) => _$ModerationItemFromJson(json);
  
  final ResourceListItem resource;
  final String realUploader;
  final int reportCount;
  final Map<String, int> reasons;
  final List<String> comments;

  Map<String, Object?> toJson() => _$ModerationItemToJson(this);
}
