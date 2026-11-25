// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'content_ref.g.dart';

/// Contenu d'un module (« Network », « Post », id) : publication, annonce, ressource, profil…
@JsonSerializable()
class ContentRef {
  const ContentRef({
    required this.module,
    required this.type,
    required this.id,
  });
  
  factory ContentRef.fromJson(Map<String, Object?> json) => _$ContentRefFromJson(json);
  
  final String module;
  final String type;
  final String id;

  Map<String, Object?> toJson() => _$ContentRefToJson(this);
}
