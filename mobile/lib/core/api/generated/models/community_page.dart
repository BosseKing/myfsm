// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'community_summary.dart';

part 'community_page.g.dart';

@JsonSerializable()
class CommunityPage {
  const CommunityPage({
    required this.items,
    required this.total,
  });
  
  factory CommunityPage.fromJson(Map<String, Object?> json) => _$CommunityPageFromJson(json);
  
  final List<CommunitySummary> items;
  final int total;

  Map<String, Object?> toJson() => _$CommunityPageToJson(this);
}
