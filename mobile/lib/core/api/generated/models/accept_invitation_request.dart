// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'accept_invitation_request.g.dart';

@JsonSerializable()
class AcceptInvitationRequest {
  const AcceptInvitationRequest({
    required this.token,
    required this.password,
    required this.confirmPassword,
  });
  
  factory AcceptInvitationRequest.fromJson(Map<String, Object?> json) => _$AcceptInvitationRequestFromJson(json);
  
  final String token;
  final String password;
  final String confirmPassword;

  Map<String, Object?> toJson() => _$AcceptInvitationRequestToJson(this);
}
