// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'search_group.dart';

part 'search_response.g.dart';

/// Limited : compte non vérifié (seules les salles sont cherchées).<br />.///
/// PeopleTooShort : personnes cherchées à partir de 3 caractères.<br />.///
/// PeopleLimited : plafond horaire de recherches de personnes atteint (les autres types restent disponibles).<br />.///
/// PeopleCapped : 100 personnes au plus par recherche : affiner la recherche.
@JsonSerializable()
class SearchResponse {
  const SearchResponse({
    required this.groups,
    required this.limited,
    required this.peopleTooShort,
    required this.peopleLimited,
    required this.peopleCapped,
  });
  
  factory SearchResponse.fromJson(Map<String, Object?> json) => _$SearchResponseFromJson(json);
  
  final List<SearchGroup> groups;
  final bool limited;
  final bool peopleTooShort;
  final bool peopleLimited;
  final bool peopleCapped;

  Map<String, Object?> toJson() => _$SearchResponseToJson(this);
}
