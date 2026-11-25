// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'user_role.dart';
import 'verification_method.dart';

part 'classmate_response.g.dart';

/// Étudiant vu par un délégué (pas d'e-mail exposé).
@JsonSerializable()
class ClassmateResponse {
  const ClassmateResponse({
    required this.id,
    required this.firstName,
    required this.lastName,
    required this.role,
    required this.isVerified,
    required this.verificationMethod,
    required this.createdAt,
  });
  
  factory ClassmateResponse.fromJson(Map<String, Object?> json) => _$ClassmateResponseFromJson(json);
  
  final String id;
  final String firstName;
  final String lastName;
  final UserRole role;
  final bool isVerified;
  final VerificationMethod? verificationMethod;
  final DateTime createdAt;

  Map<String, Object?> toJson() => _$ClassmateResponseToJson(this);
}
