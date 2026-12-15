// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'interaction_author.g.dart';

@JsonSerializable()
class InteractionAuthor {
  const InteractionAuthor({
    required this.userId,
    required this.name,
    required this.role,
    required this.handle,
    required this.avatarUrl,
  });
  
  factory InteractionAuthor.fromJson(Map<String, Object?> json) => _$InteractionAuthorFromJson(json);
  
  final String userId;
  final String name;
  final String role;
  final String? handle;
  final String? avatarUrl;

  Map<String, Object?> toJson() => _$InteractionAuthorToJson(this);
}
