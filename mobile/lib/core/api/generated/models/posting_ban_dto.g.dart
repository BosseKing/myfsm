// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'posting_ban_dto.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostingBanDto _$PostingBanDtoFromJson(Map<String, dynamic> json) =>
    PostingBanDto(
      until: DateTime.parse(json['until'] as String),
      reason: json['reason'] as String?,
    );

Map<String, dynamic> _$PostingBanDtoToJson(PostingBanDto instance) =>
    <String, dynamic>{
      'until': instance.until.toIso8601String(),
      'reason': instance.reason,
    };
