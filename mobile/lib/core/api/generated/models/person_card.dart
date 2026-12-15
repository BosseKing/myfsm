// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'person_card.g.dart';

/// Personne dans une liste. Handle / AvatarUrl : null pour un compte bloqué (aucun lien vers son profil) ou sans photo.///
/// ClassLabel : filière et niveau, jamais la classe exacte.
@JsonSerializable()
class PersonCard {
  const PersonCard({
    required this.userId,
    required this.name,
    required this.role,
    required this.handle,
    required this.avatarUrl,
    required this.classLabel,
  });
  
  factory PersonCard.fromJson(Map<String, Object?> json) => _$PersonCardFromJson(json);
  
  final String userId;
  final String name;
  final String role;
  final String? handle;
  final String? avatarUrl;
  final String? classLabel;

  Map<String, Object?> toJson() => _$PersonCardToJson(this);
}
