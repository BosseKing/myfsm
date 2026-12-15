// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'network_author.g.dart';

/// Auteur d'une publication ou d'un commentaire. Handle / AvatarUrl : null pour un compte bloqué (jamais affiché).///
/// ou sans photo. ClassLabel : filière et niveau (« LEEA · 1re année »), jamais la classe exacte.
@JsonSerializable()
class NetworkAuthor {
  const NetworkAuthor({
    required this.userId,
    required this.name,
    required this.role,
    required this.handle,
    required this.avatarUrl,
    required this.classLabel,
  });
  
  factory NetworkAuthor.fromJson(Map<String, Object?> json) => _$NetworkAuthorFromJson(json);
  
  final String userId;
  final String name;
  final String role;
  final String? handle;
  final String? avatarUrl;
  final String? classLabel;

  Map<String, Object?> toJson() => _$NetworkAuthorToJson(this);
}
