// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'post_dto.dart';

part 'post_page.g.dart';

@JsonSerializable()
class PostPage {
  const PostPage({
    required this.items,
    required this.nextCursor,
  });
  
  factory PostPage.fromJson(Map<String, Object?> json) => _$PostPageFromJson(json);
  
  final List<PostDto> items;
  final DateTime? nextCursor;

  Map<String, Object?> toJson() => _$PostPageToJson(this);
}
