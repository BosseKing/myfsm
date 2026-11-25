// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_posts_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProfilePostsPage _$ProfilePostsPageFromJson(Map<String, dynamic> json) =>
    ProfilePostsPage(
      items: (json['items'] as List<dynamic>)
          .map((e) => NetworkPost.fromJson(e as Map<String, dynamic>))
          .toList(),
      nextCursor: json['nextCursor'] == null
          ? null
          : DateTime.parse(json['nextCursor'] as String),
    );

Map<String, dynamic> _$ProfilePostsPageToJson(ProfilePostsPage instance) =>
    <String, dynamic>{
      'items': instance.items,
      'nextCursor': instance.nextCursor?.toIso8601String(),
    };
