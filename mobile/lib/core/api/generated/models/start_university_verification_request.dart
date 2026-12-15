// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'start_university_verification_request.g.dart';

@JsonSerializable()
class StartUniversityVerificationRequest {
  const StartUniversityVerificationRequest({
    required this.universityEmail,
  });
  
  factory StartUniversityVerificationRequest.fromJson(Map<String, Object?> json) => _$StartUniversityVerificationRequestFromJson(json);
  
  final String universityEmail;

  Map<String, Object?> toJson() => _$StartUniversityVerificationRequestToJson(this);
}
