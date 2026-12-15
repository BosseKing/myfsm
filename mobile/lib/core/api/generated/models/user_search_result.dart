// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'user_search_result.g.dart';

/// Résultat de recherche de comptes (jamais d'e-mail) : nom affiché et filière / niveau.
@JsonSerializable()
class UserSearchResult {
  const UserSearchResult({
    required this.userId,
    required this.name,
    required this.classLabel,
  });
  
  factory UserSearchResult.fromJson(Map<String, Object?> json) => _$UserSearchResultFromJson(json);
  
  final String userId;
  final String name;
  final String? classLabel;

  Map<String, Object?> toJson() => _$UserSearchResultToJson(this);
}
