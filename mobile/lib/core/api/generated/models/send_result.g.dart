// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'send_result.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SendResult _$SendResultFromJson(Map<String, dynamic> json) => SendResult(
  requestId: json['requestId'] as String?,
  connected: json['connected'] as bool,
);

Map<String, dynamic> _$SendResultToJson(SendResult instance) =>
    <String, dynamic>{
      'requestId': instance.requestId,
      'connected': instance.connected,
    };
