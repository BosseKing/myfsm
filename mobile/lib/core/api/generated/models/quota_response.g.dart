// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quota_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

QuotaResponse _$QuotaResponseFromJson(Map<String, dynamic> json) =>
    QuotaResponse(
      used: (json['used'] as num).toInt(),
      limit: (json['limit'] as num).toInt(),
      resetsAt: DateTime.parse(json['resetsAt'] as String),
    );

Map<String, dynamic> _$QuotaResponseToJson(QuotaResponse instance) =>
    <String, dynamic>{
      'used': instance.used,
      'limit': instance.limit,
      'resetsAt': instance.resetsAt.toIso8601String(),
    };
