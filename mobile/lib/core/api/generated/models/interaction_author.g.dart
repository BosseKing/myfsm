// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'interaction_author.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

InteractionAuthor _$InteractionAuthorFromJson(Map<String, dynamic> json) =>
    InteractionAuthor(
      userId: json['userId'] as String,
      name: json['name'] as String,
      role: json['role'] as String,
      handle: json['handle'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
    );

Map<String, dynamic> _$InteractionAuthorToJson(InteractionAuthor instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'role': instance.role,
      'handle': instance.handle,
      'avatarUrl': instance.avatarUrl,
    };
