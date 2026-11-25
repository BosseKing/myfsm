// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'search_hit.dart';
import 'search_type.dart';

part 'search_group.g.dart';

/// Total : nombre de résultats plafonné à 100 (« 99+ »), seulement en première page de la recherche complète.
@JsonSerializable()
class SearchGroup {
  const SearchGroup({
    required this.type,
    required this.items,
    required this.hasMore,
    required this.total,
  });
  
  factory SearchGroup.fromJson(Map<String, Object?> json) => _$SearchGroupFromJson(json);
  
  final SearchType type;
  final List<SearchHit> items;
  final bool hasMore;
  final int? total;

  Map<String, Object?> toJson() => _$SearchGroupToJson(this);
}
