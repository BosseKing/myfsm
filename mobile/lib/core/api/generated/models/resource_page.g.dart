// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'resource_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ResourcePage _$ResourcePageFromJson(Map<String, dynamic> json) => ResourcePage(
  items: (json['items'] as List<dynamic>)
      .map((e) => ResourceListItem.fromJson(e as Map<String, dynamic>))
      .toList(),
  total: (json['total'] as num).toInt(),
  page: (json['page'] as num).toInt(),
  pageSize: (json['pageSize'] as num).toInt(),
);

Map<String, dynamic> _$ResourcePageToJson(ResourcePage instance) =>
    <String, dynamic>{
      'items': instance.items,
      'total': instance.total,
      'page': instance.page,
      'pageSize': instance.pageSize,
    };
