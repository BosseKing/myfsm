// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'search_type.dart';

part 'search_query_request.g.dart';

@JsonSerializable()
class SearchQueryRequest {
  const SearchQueryRequest({
    required this.q,
    required this.type,
    required this.page,
  });
  
  factory SearchQueryRequest.fromJson(Map<String, Object?> json) => _$SearchQueryRequestFromJson(json);
  
  /// Texte recherché.
  final String? q;

  /// Type de résultats ; absent : « Tout » (5 résultats par type).
  final SearchType? type;

  /// Page (20 résultats ; personnes : 100 au plus, soit 5 pages).
  final int? page;

  Map<String, Object?> toJson() => _$SearchQueryRequestToJson(this);
}
