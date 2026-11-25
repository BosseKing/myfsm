// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'suggestion_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SuggestionDto _$SuggestionDtoFromJson(Map<String, dynamic> json) =>
    SuggestionDto(
      person: PersonCard.fromJson(json['person'] as Map<String, dynamic>),
      reason: json['reason'] as String,
      mutualCount: (json['mutualCount'] as num).toInt(),
    );

Map<String, dynamic> _$SuggestionDtoToJson(SuggestionDto instance) =>
    <String, dynamic>{
      'person': instance.person,
      'reason': instance.reason,
      'mutualCount': instance.mutualCount,
    };
