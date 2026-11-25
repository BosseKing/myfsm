// coverage:ignore-file
// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, unused_import, invalid_annotation_target, unnecessary_import

import 'package:json_annotation/json_annotation.dart';

part 'change_group_request.g.dart';

@JsonSerializable()
class ChangeGroupRequest {
  const ChangeGroupRequest({
    required this.groupId,
  });
  
  factory ChangeGroupRequest.fromJson(Map<String, Object?> json) => _$ChangeGroupRequestFromJson(json);
  
  final String groupId;

  Map<String, Object?> toJson() => _$ChangeGroupRequestToJson(this);
}
