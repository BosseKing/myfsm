// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'search_type.dart';

part 'search_hit.g.dart';

/// Un résultat, prêt à afficher.<br />.///
/// Id : identifiant (ou clé de salle) ; Url : page à ouvrir dans l'application.<br />.///
/// ImageUrl : photo d'une personne (/media, cookie média) ou logo d'un club (signé) ; null : initiales ou icône.<br />.///
/// Badge : « Enseignant », « Groupe secret », « Expirée »… ; Excerpt : court extrait autour du terme trouvé.
@JsonSerializable()
class SearchHit {
  const SearchHit({
    required this.type,
    required this.id,
    required this.title,
    required this.subtitle,
    required this.url,
    required this.imageUrl,
    required this.badge,
    required this.excerpt,
    required this.date,
  });
  
  factory SearchHit.fromJson(Map<String, Object?> json) => _$SearchHitFromJson(json);
  
  final SearchType type;
  final String id;
  final String title;
  final String? subtitle;
  final String url;
  final String? imageUrl;
  final String? badge;
  final String? excerpt;
  final DateTime? date;

  Map<String, Object?> toJson() => _$SearchHitToJson(this);
}
