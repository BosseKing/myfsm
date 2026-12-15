// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'posting_suspension_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostingSuspensionDto _$PostingSuspensionDtoFromJson(
  Map<String, dynamic> json,
) => PostingSuspensionDto(
  userId: json['userId'] as String,
  name: json['name'] as String,
  until: DateTime.parse(json['until'] as String),
  reason: json['reason'] as String?,
);

Map<String, dynamic> _$PostingSuspensionDtoToJson(
  PostingSuspensionDto instance,
) => <String, dynamic>{
  'userId': instance.userId,
  'name': instance.name,
  'until': instance.until.toIso8601String(),
  'reason': instance.reason,
};
