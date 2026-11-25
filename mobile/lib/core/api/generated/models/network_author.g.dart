// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'network_author.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NetworkAuthor _$NetworkAuthorFromJson(Map<String, dynamic> json) =>
    NetworkAuthor(
      userId: json['userId'] as String,
      name: json['name'] as String,
      role: json['role'] as String,
      handle: json['handle'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      classLabel: json['classLabel'] as String?,
    );

Map<String, dynamic> _$NetworkAuthorToJson(NetworkAuthor instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'role': instance.role,
      'handle': instance.handle,
      'avatarUrl': instance.avatarUrl,
      'classLabel': instance.classLabel,
    };
