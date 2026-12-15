// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'resource_list_item.dart';

part 'resource_page.g.dart';

@JsonSerializable()
class ResourcePage {
  const ResourcePage({
    required this.items,
    required this.total,
    required this.page,
    required this.pageSize,
  });
  
  factory ResourcePage.fromJson(Map<String, Object?> json) => _$ResourcePageFromJson(json);
  
  final List<ResourceListItem> items;
  final int total;
  final int page;
  final int pageSize;

  Map<String, Object?> toJson() => _$ResourcePageToJson(this);
}
