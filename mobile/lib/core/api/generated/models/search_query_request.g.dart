// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'search_query_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SearchQueryRequest _$SearchQueryRequestFromJson(Map<String, dynamic> json) =>
    SearchQueryRequest(
      q: json['q'] as String?,
      type: json['type'] == null ? null : SearchType.fromJson(json['type']),
      page: (json['page'] as num?)?.toInt(),
    );

Map<String, dynamic> _$SearchQueryRequestToJson(SearchQueryRequest instance) =>
    <String, dynamic>{
      'q': instance.q,
      'type': instance.type,
      'page': instance.page,
    };
