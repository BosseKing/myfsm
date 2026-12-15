// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'network_post.dart';

part 'profile_posts_page.g.dart';

@JsonSerializable()
class ProfilePostsPage {
  const ProfilePostsPage({
    required this.items,
    required this.nextCursor,
  });
  
  factory ProfilePostsPage.fromJson(Map<String, Object?> json) => _$ProfilePostsPageFromJson(json);
  
  final List<NetworkPost> items;
  final DateTime? nextCursor;

  Map<String, Object?> toJson() => _$ProfilePostsPageToJson(this);
}
