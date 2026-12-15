// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'post_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostPage _$PostPageFromJson(Map<String, dynamic> json) => PostPage(
  items: (json['items'] as List<dynamic>)
      .map((e) => PostDto.fromJson(e as Map<String, dynamic>))
      .toList(),
  nextCursor: json['nextCursor'] == null
      ? null
      : DateTime.parse(json['nextCursor'] as String),
);

Map<String, dynamic> _$PostPageToJson(PostPage instance) => <String, dynamic>{
  'items': instance.items,
  'nextCursor': instance.nextCursor?.toIso8601String(),
};
