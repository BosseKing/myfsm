// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'announcement_summary.dart';
import 'feed_item_type.dart';
import 'feed_post.dart';
import 'network_post.dart';
import 'resource_group_dto.dart';

part 'feed_item.g.dart';

@JsonSerializable()
class FeedItem {
  const FeedItem({
    required this.type,
    required this.at,
    required this.isNew,
    required this.announcement,
    required this.resources,
    this.post,
    this.networkPost,
  });
  
  factory FeedItem.fromJson(Map<String, Object?> json) => _$FeedItemFromJson(json);
  
  final FeedItemType type;
  final DateTime at;
  final bool isNew;
  final AnnouncementSummary? announcement;
  final ResourceGroupDto? resources;
  final FeedPost? post;
  final NetworkPost? networkPost;

  Map<String, Object?> toJson() => _$FeedItemToJson(this);
}
