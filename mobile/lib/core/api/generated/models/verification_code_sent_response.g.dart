// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'verification_code_sent_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

VerificationCodeSentResponse _$VerificationCodeSentResponseFromJson(
  Map<String, dynamic> json,
) => VerificationCodeSentResponse(
  expiresAt: DateTime.parse(json['expiresAt'] as String),
  resendAvailableAt: DateTime.parse(json['resendAvailableAt'] as String),
);

Map<String, dynamic> _$VerificationCodeSentResponseToJson(
  VerificationCodeSentResponse instance,
) => <String, dynamic>{
  'expiresAt': instance.expiresAt.toIso8601String(),
  'resendAvailableAt': instance.resendAvailableAt.toIso8601String(),
};
