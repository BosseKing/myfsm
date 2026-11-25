// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'connection_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ConnectionDto _$ConnectionDtoFromJson(Map<String, dynamic> json) =>
    ConnectionDto(
      person: PersonCard.fromJson(json['person'] as Map<String, dynamic>),
      connectedAt: DateTime.parse(json['connectedAt'] as String),
    );

Map<String, dynamic> _$ConnectionDtoToJson(ConnectionDto instance) =>
    <String, dynamic>{
      'person': instance.person,
      'connectedAt': instance.connectedAt.toIso8601String(),
    };
