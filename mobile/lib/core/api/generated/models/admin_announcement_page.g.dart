// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'admin_announcement_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AdminAnnouncementPage _$AdminAnnouncementPageFromJson(
  Map<String, dynamic> json,
) => AdminAnnouncementPage(
  items: (json['items'] as List<dynamic>)
      .map((e) => AnnouncementSummary.fromJson(e as Map<String, dynamic>))
      .toList(),
  total: (json['total'] as num).toInt(),
  page: (json['page'] as num).toInt(),
  pageSize: (json['pageSize'] as num).toInt(),
);

Map<String, dynamic> _$AdminAnnouncementPageToJson(
  AdminAnnouncementPage instance,
) => <String, dynamic>{
  'items': instance.items,
  'total': instance.total,
  'page': instance.page,
  'pageSize': instance.pageSize,
};
