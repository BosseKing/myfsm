// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'user_id_request.g.dart';

@JsonSerializable()
class UserIdRequest {
  const UserIdRequest({
    required this.userId,
  });
  
  factory UserIdRequest.fromJson(Map<String, Object?> json) => _$UserIdRequestFromJson(json);
  
  final String userId;

  Map<String, Object?> toJson() => _$UserIdRequestToJson(this);
}
