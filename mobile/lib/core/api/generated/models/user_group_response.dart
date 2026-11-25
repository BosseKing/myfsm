// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'user_group_response.g.dart';

@JsonSerializable()
class UserGroupResponse {
  const UserGroupResponse({
    required this.id,
    required this.fullName,
  });
  
  factory UserGroupResponse.fromJson(Map<String, Object?> json) => _$UserGroupResponseFromJson(json);
  
  final String id;
  final String fullName;

  Map<String, Object?> toJson() => _$UserGroupResponseToJson(this);
}
