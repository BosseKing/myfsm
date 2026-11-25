// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_stats_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourceStatsResponse _$ResourceStatsResponseFromJson(
  Map<String, dynamic> json,
) => ResourceStatsResponse(
  visible: (json['visible'] as num).toInt(),
  addedLast7Days: (json['addedLast7Days'] as num).toInt(),
  hidden: (json['hidden'] as num).toInt(),
  reported: (json['reported'] as num).toInt(),
  removed: (json['removed'] as num).toInt(),
  downloads: (json['downloads'] as num).toInt(),
  byProgram: (json['byProgram'] as List<dynamic>)
      .map((e) => ResourceProgramStat.fromJson(e as Map<String, dynamic>))
      .toList(),
  mostDownloaded: (json['mostDownloaded'] as List<dynamic>)
      .map((e) => ResourceListItem.fromJson(e as Map<String, dynamic>))
      .toList(),
);

Map<String, dynamic> _$ResourceStatsResponseToJson(
  ResourceStatsResponse instance,
) => <String, dynamic>{
  'visible': instance.visible,
  'addedLast7Days': instance.addedLast7Days,
  'hidden': instance.hidden,
  'reported': instance.reported,
  'removed': instance.removed,
  'downloads': instance.downloads,
  'byProgram': instance.byProgram,
  'mostDownloaded': instance.mostDownloaded,
};
