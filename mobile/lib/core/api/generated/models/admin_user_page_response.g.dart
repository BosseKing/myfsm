// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'admin_user_page_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AdminUserPageResponse _$AdminUserPageResponseFromJson(
  Map<String, dynamic> json,
) => AdminUserPageResponse(
  items: (json['items'] as List<dynamic>)
      .map((e) => AdminUserResponse.fromJson(e as Map<String, dynamic>))
      .toList(),
  page: (json['page'] as num).toInt(),
  pageSize: (json['pageSize'] as num).toInt(),
  totalCount: (json['totalCount'] as num).toInt(),
);

Map<String, dynamic> _$AdminUserPageResponseToJson(
  AdminUserPageResponse instance,
) => <String, dynamic>{
  'items': instance.items,
  'page': instance.page,
  'pageSize': instance.pageSize,
  'totalCount': instance.totalCount,
};
