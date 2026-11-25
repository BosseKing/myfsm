// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'search_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SearchResponse _$SearchResponseFromJson(Map<String, dynamic> json) =>
    SearchResponse(
      groups: (json['groups'] as List<dynamic>)
          .map((e) => SearchGroup.fromJson(e as Map<String, dynamic>))
          .toList(),
      limited: json['limited'] as bool,
      peopleTooShort: json['peopleTooShort'] as bool,
      peopleLimited: json['peopleLimited'] as bool,
      peopleCapped: json['peopleCapped'] as bool,
    );

Map<String, dynamic> _$SearchResponseToJson(SearchResponse instance) =>
    <String, dynamic>{
      'groups': instance.groups,
      'limited': instance.limited,
      'peopleTooShort': instance.peopleTooShort,
      'peopleLimited': instance.peopleLimited,
      'peopleCapped': instance.peopleCapped,
    };
