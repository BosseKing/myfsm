// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'person_card.dart';

part 'suggestion_dto.g.dart';

/// Reason : « 3 connexions en commun », « Même classe », « Même niveau », « Club Robotique ».
@JsonSerializable()
class SuggestionDto {
  const SuggestionDto({
    required this.person,
    required this.reason,
    required this.mutualCount,
  });
  
  factory SuggestionDto.fromJson(Map<String, Object?> json) => _$SuggestionDtoFromJson(json);
  
  final PersonCard person;
  final String reason;
  final int mutualCount;

  Map<String, Object?> toJson() => _$SuggestionDtoToJson(this);
}
