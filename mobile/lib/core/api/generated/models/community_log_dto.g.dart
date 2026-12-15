// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'community_log_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CommunityLogDto _$CommunityLogDtoFromJson(Map<String, dynamic> json) =>
    CommunityLogDto(
      action: CommunityAction.fromJson(json['action']),
      actorName: json['actorName'] as String,
      note: json['note'] as String?,
      createdAt: DateTime.parse(json['createdAt'] as String),
    );

Map<String, dynamic> _$CommunityLogDtoToJson(CommunityLogDto instance) =>
    <String, dynamic>{
      'action': instance.action,
      'actorName': instance.actorName,
      'note': instance.note,
      'createdAt': instance.createdAt.toIso8601String(),
    };
