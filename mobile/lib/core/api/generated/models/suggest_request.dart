// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'suggest_request.g.dart';

@JsonSerializable()
class SuggestRequest {
  const SuggestRequest({
    required this.q,
  });
  
  factory SuggestRequest.fromJson(Map<String, Object?> json) => _$SuggestRequestFromJson(json);
  
  /// Texte recherché (2 caractères au moins, 3 pour les personnes ; 100 au plus). Jamais journalisé.
  final String? q;

  Map<String, Object?> toJson() => _$SuggestRequestToJson(this);
}
