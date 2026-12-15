// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'search_group.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SearchGroup _$SearchGroupFromJson(Map<String, dynamic> json) => SearchGroup(
  type: SearchType.fromJson(json['type']),
  items: (json['items'] as List<dynamic>)
      .map((e) => SearchHit.fromJson(e as Map<String, dynamic>))
      .toList(),
  hasMore: json['hasMore'] as bool,
  total: (json['total'] as num?)?.toInt(),
);

Map<String, dynamic> _$SearchGroupToJson(SearchGroup instance) =>
    <String, dynamic>{
      'type': instance.type,
      'items': instance.items,
      'hasMore': instance.hasMore,
      'total': instance.total,
    };
