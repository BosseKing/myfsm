// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'people_limit_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PeopleLimitDto _$PeopleLimitDtoFromJson(Map<String, dynamic> json) =>
    PeopleLimitDto(
      userId: json['userId'] as String,
      name: json['name'] as String,
      role: json['role'] as String,
      hours: (json['hours'] as num).toInt(),
      lastAt: DateTime.parse(json['lastAt'] as String),
    );

Map<String, dynamic> _$PeopleLimitDtoToJson(PeopleLimitDto instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'role': instance.role,
      'hours': instance.hours,
      'lastAt': instance.lastAt.toIso8601String(),
    };
