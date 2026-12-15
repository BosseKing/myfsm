// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'user_role.dart';

part 'invite_user_request.g.dart';

@JsonSerializable()
class InviteUserRequest {
  const InviteUserRequest({
    required this.firstName,
    required this.lastName,
    required this.email,
    required this.role,
  });
  
  factory InviteUserRequest.fromJson(Map<String, Object?> json) => _$InviteUserRequestFromJson(json);
  
  final String firstName;
  final String lastName;
  final String email;
  final UserRole role;

  Map<String, Object?> toJson() => _$InviteUserRequestToJson(this);
}
