// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_page.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunityPage _$CommunityPageFromJson(Map<String, dynamic> json) =>
    CommunityPage(
      items: (json['items'] as List<dynamic>)
          .map((e) => CommunitySummary.fromJson(e as Map<String, dynamic>))
          .toList(),
      total: (json['total'] as num).toInt(),
    );

Map<String, dynamic> _$CommunityPageToJson(CommunityPage instance) =>
    <String, dynamic>{'items': instance.items, 'total': instance.total};
