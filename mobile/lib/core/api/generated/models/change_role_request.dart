// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

import 'user_role.dart';

part 'change_role_request.g.dart';

@JsonSerializable()
class ChangeRoleRequest {
  const ChangeRoleRequest({
    required this.role,
  });
  
  factory ChangeRoleRequest.fromJson(Map<String, Object?> json) => _$ChangeRoleRequestFromJson(json);
  
  final UserRole role;

  Map<String, Object?> toJson() => _$ChangeRoleRequestToJson(this);
}
