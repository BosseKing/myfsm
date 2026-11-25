// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'user_group_response.dart';
import 'user_role.dart';
import 'user_status.dart';
import 'verification_method.dart';

part 'current_user_response.g.dart';

@JsonSerializable()
class CurrentUserResponse {
  const CurrentUserResponse({
    required this.id,
    required this.firstName,
    required this.lastName,
    required this.email,
    required this.role,
    required this.status,
    required this.isVerified,
    required this.verificationMethod,
    required this.universityEmail,
    required this.group,
    required this.mustReselectGroup,
    required this.canChangeGroup,
    required this.nextGroupChangeAllowedAt,
    required this.mustChangePassword,
    this.hideFromSearch = false,
  });
  
  factory CurrentUserResponse.fromJson(Map<String, Object?> json) => _$CurrentUserResponseFromJson(json);
  
  final String id;
  final String firstName;
  final String lastName;
  final String email;
  final UserRole role;
  final UserStatus status;
  final bool isVerified;
  final VerificationMethod? verificationMethod;
  final String? universityEmail;
  final UserGroupResponse? group;
  final bool mustReselectGroup;
  final bool canChangeGroup;
  final DateTime? nextGroupChangeAllowedAt;
  final bool mustChangePassword;
  final bool hideFromSearch;

  Map<String, Object?> toJson() => _$CurrentUserResponseToJson(this);
}
