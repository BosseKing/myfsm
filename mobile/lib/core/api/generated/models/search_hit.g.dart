// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'search_hit.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SearchHit _$SearchHitFromJson(Map<String, dynamic> json) => SearchHit(
  type: SearchType.fromJson(json['type']),
  id: json['id'] as String,
  title: json['title'] as String,
  subtitle: json['subtitle'] as String?,
  url: json['url'] as String,
  imageUrl: json['imageUrl'] as String?,
  badge: json['badge'] as String?,
  excerpt: json['excerpt'] as String?,
  date: json['date'] == null ? null : DateTime.parse(json['date'] as String),
);

Map<String, dynamic> _$SearchHitToJson(SearchHit instance) => <String, dynamic>{
  'type': instance.type,
  'id': instance.id,
  'title': instance.title,
  'subtitle': instance.subtitle,
  'url': instance.url,
  'imageUrl': instance.imageUrl,
  'badge': instance.badge,
  'excerpt': instance.excerpt,
  'date': instance.date?.toIso8601String(),
};
