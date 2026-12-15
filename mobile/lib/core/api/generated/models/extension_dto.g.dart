// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'extension_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ExtensionDto _$ExtensionDtoFromJson(Map<String, dynamic> json) => ExtensionDto(
  id: json['id'] as String,
  userId: json['userId'] as String?,
  groupId: json['groupId'] as String?,
  name: json['name'] as String,
  dueAt: DateTime.parse(json['dueAt'] as String),
);

Map<String, dynamic> _$ExtensionDtoToJson(ExtensionDto instance) =>
    <String, dynamic>{
      'id': instance.id,
      'userId': instance.userId,
      'groupId': instance.groupId,
      'name': instance.name,
      'dueAt': instance.dueAt.toIso8601String(),
    };
