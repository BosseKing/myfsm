// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'user_search_result.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UserSearchResult _$UserSearchResultFromJson(Map<String, dynamic> json) =>
    UserSearchResult(
      userId: json['userId'] as String,
      name: json['name'] as String,
      classLabel: json['classLabel'] as String?,
    );

Map<String, dynamic> _$UserSearchResultToJson(UserSearchResult instance) =>
    <String, dynamic>{
      'userId': instance.userId,
      'name': instance.name,
      'classLabel': instance.classLabel,
    };
