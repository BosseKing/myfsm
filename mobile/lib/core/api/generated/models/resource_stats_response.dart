// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'resource_list_item.dart';
import 'resource_program_stat.dart';

part 'resource_stats_response.g.dart';

/// Chiffres des ressources pour le tableau de bord de l'administration.
@JsonSerializable()
class ResourceStatsResponse {
  const ResourceStatsResponse({
    required this.visible,
    required this.addedLast7Days,
    required this.hidden,
    required this.reported,
    required this.removed,
    required this.downloads,
    required this.byProgram,
    required this.mostDownloaded,
  });
  
  factory ResourceStatsResponse.fromJson(Map<String, Object?> json) => _$ResourceStatsResponseFromJson(json);
  
  final int visible;
  final int addedLast7Days;
  final int hidden;
  final int reported;
  final int removed;
  final int downloads;
  final List<ResourceProgramStat> byProgram;
  final List<ResourceListItem> mostDownloaded;

  Map<String, Object?> toJson() => _$ResourceStatsResponseToJson(this);
}
