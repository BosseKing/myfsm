// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'verification_code_sent_response.g.dart';

@JsonSerializable()
class VerificationCodeSentResponse {
  const VerificationCodeSentResponse({
    required this.expiresAt,
    required this.resendAvailableAt,
  });
  
  factory VerificationCodeSentResponse.fromJson(Map<String, Object?> json) => _$VerificationCodeSentResponseFromJson(json);
  
  final DateTime expiresAt;
  final DateTime resendAvailableAt;

  Map<String, Object?> toJson() => _$VerificationCodeSentResponseToJson(this);
}
