// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'posting_suspension_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PostingSuspensionRequest _$PostingSuspensionRequestFromJson(
  Map<String, dynamic> json,
) => PostingSuspensionRequest(
  until: DateTime.parse(json['until'] as String),
  reason: json['reason'] as String,
);

Map<String, dynamic> _$PostingSuspensionRequestToJson(
  PostingSuspensionRequest instance,
) => <String, dynamic>{
  'until': instance.until.toIso8601String(),
  'reason': instance.reason,
};
