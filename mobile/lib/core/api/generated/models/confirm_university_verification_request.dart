// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'confirm_university_verification_request.g.dart';

@JsonSerializable()
class ConfirmUniversityVerificationRequest {
  const ConfirmUniversityVerificationRequest({
    required this.code,
  });
  
  factory ConfirmUniversityVerificationRequest.fromJson(Map<String, Object?> json) => _$ConfirmUniversityVerificationRequestFromJson(json);
  
  final String code;

  Map<String, Object?> toJson() => _$ConfirmUniversityVerificationRequestToJson(this);
}
